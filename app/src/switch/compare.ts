import { draftKind, isRunning } from "../data/sessionDrafts";
import type { Movements } from "../rules/movement";
import type { RepMaxRecord } from "../rules/rep-max-record";
import type { Session } from "../rules/session";
import type { Database } from "../storage/database";
import type { Row, Value } from "../storage/sqlite";
import { ATHLETE_ID, type LeftOut, records, sessionDrafts, sessions } from "../storage/tables";

// What the athlete did on each side since the last copy (#1139, screen 4 of passer-a-l-appli-ecrans.html). The fresh copy
// of the site is in a database aside. Rows are compared by their id, which a copy keeps, never counted by a date alone:
// what cannot be told is new, and the athlete is asked. Nothing is ever said to be deleted on the site without a proof.

/** What is new on the site. */
export interface NewThere {
  /** Noted or corrected there. */
  readonly sessions: readonly Session[];
  /** Without those of these sessions. */
  readonly records: readonly RepMaxRecord[];
  /** Skills, weights, movements, settings, PRs put aside. */
  readonly others: number;
  /** By id: some may be known there only. */
  readonly movements: Movements;
  /** All of them, to know them again after the athlete left them out. */
  readonly rows: readonly LeftOut[];
}

/** What is new on this phone, and that the logbook of the site would erase. */
export interface NewHere {
  readonly sessions: number;
  readonly records: number;
  readonly others: number;
  /** Sessions being typed. */
  readonly drafts: number;
  /** Deleted here, still on the site: they would come back. */
  readonly deleted: number;
  /** A session is half done. Nothing takes its place before it is over. */
  readonly run: boolean;
}

export interface Comparison {
  readonly there: NewThere;
  readonly here: NewHere;
  /** What came with the last copy and was surely deleted on the site since. */
  readonly deletedThere: number;
  /** The logbook to keep without asking anything, or the athlete chooses. */
  readonly keeps: "site" | "phone" | "ask";
}

/** The rows of a copy are written before it is dated; one much older than that was changed under a clock set back. */
const COPYING_MS = 2 * 60 * 60 * 1000;

/** The clock of the site and that of the phone are never quite the same. */
const CLOCKS_MS = 10 * 60 * 1000;

const before = (instant: string, ms: number) => new Date(Date.parse(instant) - ms).toISOString();

/** Whether a row is as the last copy wrote it: its date is that of the copying, neither later nor much earlier. */
export const isUntouched = (changed: string, base: string) => changed <= base && changed >= before(base, COPYING_MS);

/** A row that an athlete enters. `key` is what the two sides know it by. */
interface Entered {
  readonly key: string;
  readonly id: string;
  readonly created: string;
  /** Its last change by the athlete. */
  readonly at: string;
  /** Its last change in this database, whoever made it. */
  readonly changed: string;
  /** What it goes with: the session of a record, the one press of « Ignorer ». */
  readonly of: string | null;
}

/** What each table is read with: `key`, the date of the last change by the athlete, `of`, and which rows. */
const ENTERED = {
  sessions: ["id", "updated_at", "null", "true"],
  rep_max_records: ["id", "updated_at", "session_id", "true"],
  skill_achievements: ["id", "updated_at", "null", "true"],
  body_weights: ["id", "updated_at", "null", "source is null"],
  pr_attempt_dismissals: ["movement_id || ' ' || reps", "created_at", "movement_id || ' ' || created_at", "true"],
  // Only there or not: one that the catalogue has too may have the id and the date of the catalogue on one side.
  movements: ["name_key", "''", "null", "created_by_athlete_id is not null"],
} as const;

type Table = keyof typeof ENTERED;

export const enteredTables = Object.keys(ENTERED) as readonly Table[];

export async function rowsEntered(database: Database, table: Table): Promise<ReadonlyMap<string, Entered>> {
  const [key, at, of, where] = ENTERED[table];
  const rows = await database.query(
    `select ${key} as key, id, created_at as created, ${at} as at, changed_at as changed, ${of} as "of"
    from ${table} where ${where}`,
  );
  return new Map(
    rows.map((row) => [
      String(row.key),
      {
        key: String(row.key),
        id: String(row.id),
        created: String(row.created),
        at: String(row.at),
        changed: String(row.changed),
        of: row.of === null ? null : String(row.of),
      },
    ]),
  );
}

/** When each row that is no longer here was deleted, by table and id. */
export async function deletionsOf(database: Database): Promise<ReadonlyMap<string, string>> {
  const rows = await database.query("select table_name, row_id, deleted_at from deletions");
  return new Map(rows.map((row) => [`${row.table_name} ${row.row_id}`, String(row.deleted_at)]));
}

interface Found {
  readonly there: readonly Entered[];
  readonly here: readonly Entered[];
  readonly deletedHere: readonly Entered[];
  readonly deletedThere: number;
}

/**
 * One table. `base` is when the last copy was made, by the clock of the phone; null when this logbook never came from the
 * site, and then all that is on one side is new.
 */
function compareRows(
  site: ReadonlyMap<string, Entered>,
  phone: ReadonlyMap<string, Entered>,
  base: string | null,
  deletedAt: (id: string) => string | undefined,
): Found {
  const there: Entered[] = [];
  const here: Entered[] = [];
  const deletedHere: Entered[] = [];
  let deletedThere = 0;
  const maybeSince = (row: Entered) => base === null || row.at > before(base, CLOCKS_MS);
  /** The athlete's hand, not the app's, which leaves `at` as it is. */
  const touched = (row: Entered) =>
    base === null || (row.at > base && row.changed > base) || row.changed < before(base, COPYING_MS);

  for (const row of site.values()) {
    const one = phone.get(row.key);
    if (one) {
      if (row.at === one.at) continue;
      if (row.at > one.at || maybeSince(row)) there.push(row);
      if (one.at > row.at || touched(one)) here.push(one);
      continue;
    }
    const deleted = deletedAt(row.id);
    if (deleted !== undefined) deletedHere.push(row);
    if (deleted === undefined || row.at > deleted || maybeSince(row)) there.push(row);
  }
  for (const row of phone.values()) {
    if (site.has(row.key)) continue;
    if (base !== null && row.created <= base && row.at <= base && isUntouched(row.changed, base)) deletedThere++;
    else here.push(row);
  }
  return { there, here, deletedHere, deletedThere };
}

/** Compares the logbook of this phone with a fresh copy of the site. `known` is what the athlete left out before. */
export async function compare(
  phone: Database,
  site: Database,
  base: string | null,
  known: readonly LeftOut[] = [],
): Promise<Comparison> {
  const deletions = await deletionsOf(phone);
  const found = {} as Record<Table, Found>;
  for (const table of enteredTables) {
    found[table] = compareRows(await rowsEntered(site, table), await rowsEntered(phone, table), base, (id) =>
      deletions.get(`${table} ${id}`),
    );
  }

  const toldBefore = new Set(known.map(({ table, id, at }) => `${table} ${id} ${at}`));
  const news = (table: Table) => found[table].there.filter(({ id, at }) => !toldBefore.has(`${table} ${id} ${at}`));
  const newSessions = news("sessions");
  const sessionsThere = new Set(newSessions.map(({ id }) => id));
  const recordsThere = news("rep_max_records").filter(({ of }) => of === null || !sessionsThere.has(of));
  // They have no date there: what they say tells them from others.
  const settingsRow = { table: "athletes", id: ATHLETE_ID, at: await settingsOf(site) };
  const changed = await settingsChanged(phone, site, base);
  const isTold = toldBefore.has(`${settingsRow.table} ${settingsRow.id} ${settingsRow.at}`);
  const settings = changed === "site" && isTold ? null : changed;
  const othersThere = (["skill_achievements", "body_weights", "movements"] as const).map(news);
  const asideThere = news("pr_attempt_dismissals");
  const there: NewThere = {
    sessions: await some(site, sessions, newSessions),
    records: await some(site, records, recordsThere),
    movements: await site.movements(),
    others:
      othersThere.reduce((sum, rows) => sum + rows.length, 0) + pressesOf(asideThere) + Number(settings === "site"),
    rows: [
      ...enteredTables.flatMap((table) => news(table).map(({ id, at }) => ({ table, id, at }))),
      ...(settings === "site" ? [settingsRow] : []),
    ],
  };

  const sessionsHere = new Set(found.sessions.here.map(({ id }) => id));
  const drafts = (await phone.all(sessionDrafts)).filter(({ id }) => draftKind(id) === "typed");
  const goneSessions = new Set(found.sessions.deletedHere.map(({ id }) => id));
  const here: NewHere = {
    sessions: sessionsHere.size,
    records: found.rep_max_records.here.filter(({ of }) => of === null || !sessionsHere.has(of)).length,
    others:
      found.skill_achievements.here.length +
      found.body_weights.here.length +
      found.movements.here.length +
      pressesOf(found.pr_attempt_dismissals.here) +
      Number(settings === "phone") +
      // No copy brings a rating: they were all given here.
      (await phone.query("select id from session_feelings")).filter(({ id }) => !sessionsHere.has(String(id))).length +
      (await linksChanged(phone, site, base)),
    drafts: drafts.length,
    deleted:
      goneSessions.size +
      found.rep_max_records.deletedHere.filter(({ of }) => of === null || !goneSessions.has(of)).length +
      found.skill_achievements.deletedHere.length +
      found.body_weights.deletedHere.length +
      (await weighInsDeleted(phone, site)),
    run: await isRunning(phone),
  };

  const deletedThere = (["sessions", "rep_max_records", "skill_achievements", "body_weights"] as const).reduce(
    (sum, table) => sum + found[table].deletedThere,
    0,
  );
  const isNewThere = there.sessions.length + there.records.length + there.others > 0;
  const isNewHere = here.sessions + here.records + here.others + here.drafts + here.deleted > 0 || here.run;
  return { there, here, deletedThere, keeps: !isNewHere ? "site" : isNewThere ? "ask" : "phone" };
}

/** « Ignorer » is one answer, at one rep count or at all those of a lift. */
export const pressesOf = (rows: readonly Entered[]) => new Set(rows.map(({ of }) => of)).size;

const some = <T>(
  database: Database,
  kind: Parameters<typeof database.all<T>>[0],
  rows: readonly Entered[],
): Promise<readonly T[]> => database.all(kind, ...idsIn(rows.map(({ id }) => id)));

/** A condition that takes any number of ids. */
export const idsIn = (ids: readonly string[]): [string, Value] => [
  "id in (select value from json_each(?))",
  JSON.stringify(ids),
];

/** The settings as one text, to compare two logbooks. */
export async function settingsOf(data: Database): Promise<string> {
  const [row] = await data.query("select * from athletes");
  return JSON.stringify({ ...row, changed_at: null });
}

/** On which side the settings were changed. They have one date, that of this phone. */
async function settingsChanged(phone: Database, site: Database, base: string | null): Promise<"site" | "phone" | null> {
  // Those of a logbook that never came from the site were chosen to begin it.
  if (base === null) return null;
  if ((await settingsOf(phone)) === (await settingsOf(site))) return null;
  const [row] = await phone.query("select changed_at as changed from athletes");
  const changed = String(row?.changed);
  return changed > base || changed < before(base, COPYING_MS) ? "phone" : "site";
}

/** How many workouts the athlete linked to a session here, or put aside, and that the site has otherwise. */
async function linksChanged(phone: Database, site: Database, base: string | null): Promise<number> {
  const read = "select provider || ' ' || source_id as key, session_id, dismissed_session_id, changed_at from workouts";
  // A session that is deleted here takes the link with it: it is told by itself.
  const sessionIds = new Set((await phone.query("select id from sessions")).map(({ id }) => id));
  const known = (id: Value) => (sessionIds.has(id ?? "") ? id : null);
  const link = (row: Row) => `${known(row.session_id ?? null)} ${known(row.dismissed_session_id ?? null)}`;
  const there = new Map((await site.query(read)).map((row) => [row.key, link(row)]));
  return (await phone.query(read)).filter((row) => {
    const former = there.get(row.key ?? "");
    // One that only this phone has goes with its link where its session does (received.ts).
    if (former === undefined || former === link(row)) return false;
    const changed = String(row.changed_at);
    return base === null || changed > base || changed < before(base, COPYING_MS);
  }).length;
}

/** A weigh-in of an application that is deleted here keeps its row, without its values. */
async function weighInsDeleted(phone: Database, site: Database): Promise<number> {
  const read = "select source || ' ' || source_at as key from body_weights where source is not null and weight_kg is";
  const there = new Set((await site.query(`${read} not null`)).map(({ key }) => key));
  return (await phone.query(`${read} null`)).filter(({ key }) => there.has(key ?? "")).length;
}
