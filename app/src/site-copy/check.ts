import { allRuns, draftKind } from "../data/sessionDrafts";
import { Decimal } from "../rules/decimal";
import { prRulesCurrentPr } from "../rules/pr-rules";
import type { RepMaxRecord } from "../rules/rep-max-record";
import type { SkillCatalogue } from "../rules/skill-catalogue";
import { newSkillProgress, skillProgressLevelOf, skillProgressStateOf } from "../rules/skill-progress";
import type { Database } from "../storage/database";
import { achievements, type CopyDifference, type CopyFigures, records, sessionDrafts } from "../storage/tables";
import type { MovementIds, SiteFigures } from "./site-rows";

// Whether the database holds what the site does. Everything here is counted in the database, and worked out by the rules
// of the app; the figures of the site come from its own queries, not from the rows it sent.

/** The tables of each area whose rows are counted, by the names they have on both sides. */
const COUNTED = {
  sessions: ["sessions"],
  content: ["session_parts", "strength_sets", "part_movements", "part_movement_quantities", "planned_sets"],
  records: ["rep_max_records"],
  weights: ["body_weights"],
  watch: ["workouts", "nights"],
  archive: ["wearable_records"],
  dismissals: ["pr_attempt_dismissals"],
} as const;

/** The loads of each table: what is added up, each value as many times as `times`. */
const LOADS = {
  strength_sets: "select load_kg as kg, reps * count(*) as times from strength_sets group by load_kg, reps",
  part_movement_quantities:
    "select value as kg, count(*) as times from part_movement_quantities where unit = 'kg' group by value",
  planned_sets: "select load_kg as kg, count(*) as times from planned_sets where load_kg is not null group by load_kg",
  rep_max_records: "select load_kg as kg, count(*) as times from rep_max_records group by load_kg",
  body_weights: "select weight_kg as kg, count(*) as times from body_weights where weight_kg is not null group by 1",
} as const;

/** Never as numbers, which would not add up exactly. */
async function totalKg(database: Database, table: keyof typeof LOADS): Promise<Decimal> {
  const rows = await database.query(LOADS[table]);
  return rows.reduce((sum, { kg, times }) => sum.plus(Decimal.of(String(kg)).times(Number(times))), Decimal.of(0));
}

async function count(database: Database, rows: string): Promise<number> {
  return Number((await database.query(`select count(*) as n from ${rows}`))[0]?.n);
}

const prKey = (movementId: string, reps: number) => `${movementId} ${reps}`;

/** The current PR of each lift and rep count. */
async function currentPrs(database: Database): Promise<ReadonlyMap<string, RepMaxRecord>> {
  const groups = new Map<string, RepMaxRecord[]>();
  for (const record of await database.all(records)) {
    const key = prKey(record.movementId, record.reps);
    groups.set(key, [...(groups.get(key) ?? []), record]);
  }
  return new Map(
    [...groups].flatMap(([key, group]) => {
      const pr = prRulesCurrentPr(group);
      return pr ? [[key, pr]] : [];
    }),
  );
}

async function skillLevels(database: Database): Promise<Readonly<Record<string, number>>> {
  return Object.fromEntries((await database.all(achievements)).map((a) => [a.skillKey, a.level]));
}

/** What the screens show of a database. */
export async function figuresOf(database: Database, skills: SkillCatalogue): Promise<CopyFigures> {
  const total = await totalKg(database, "strength_sets");
  return {
    sessions: await count(database, "sessions"),
    records: await count(database, "rep_max_records"),
    prs: (await currentPrs(database)).size,
    skills: newSkillProgress(skills, await skillLevels(database)).achieved.size,
    totalKg: total.toString(),
    addedMovements: await count(database, "movements where created_by_athlete_id is not null"),
    watch: (await count(database, "nights")) + (await count(database, "workouts")),
  };
}

/** What is not the same here as on the site, in the order of COPY_AREAS; none when everything matches. */
export async function differencesOf(
  database: Database,
  site: SiteFigures,
  id: MovementIds,
  skills: SkillCatalogue,
): Promise<readonly CopyDifference[]> {
  const kg = (table: string) => {
    const value = site.totalsKg[table];
    if (value === undefined) throw new Error(`The site gives no total of ${table}`);
    return Decimal.of(value);
  };
  /** Of tables that belong together: any that differs shows, even when their sums are the same. */
  const counts = async (area: keyof typeof COUNTED, loads?: keyof typeof LOADS): Promise<CopyDifference[]> => {
    let same = true;
    let there = 0;
    let here = 0;
    for (const table of COUNTED[area]) {
      const given = site.counts[table];
      if (given === undefined) throw new Error(`The site gives no count of ${table}`);
      const found = await count(database, table);
      same &&= given === found;
      there += given;
      here += found;
    }
    if (!same) return [{ area, site: String(there), here: String(here), unit: null, missing: [], changed: [] }];
    return loads ? totals(area, loads) : [];
  };
  const totals = async (area: CopyDifference["area"], ...tables: (keyof typeof LOADS)[]): Promise<CopyDifference[]> => {
    let same = true;
    let there = Decimal.of(0);
    let here = Decimal.of(0);
    for (const table of tables) {
      const [given, found] = [kg(table), await totalKg(database, table)];
      same &&= given.equals(found);
      there = there.plus(given);
      here = here.plus(found);
    }
    return same ? [] : [{ area, site: String(there), here: String(here), unit: "kg", missing: [], changed: [] }];
  };

  return [
    ...(await counts("sessions")),
    ...(await counts("content")),
    ...(await counts("records")),
    ...(await prDifferences(database, site, id)),
    ...skillDifferences(await skillLevels(database), site, skills),
    ...(await totals("loads", "strength_sets", "part_movement_quantities", "planned_sets", "rep_max_records")),
    ...(await counts("weights", "body_weights")),
    ...(await counts("watch")),
    ...(await counts("archive")),
    ...(await counts("dismissals")),
  ];
}

async function prDifferences(database: Database, site: SiteFigures, id: MovementIds): Promise<CopyDifference[]> {
  const here = new Map(await currentPrs(database));
  const size = here.size;
  const names = await database.movements();
  const name = (movementId: string, reps: number) => `${names.get(movementId)?.name ?? "?"}, ${reps}RM`;
  const missing: string[] = [];
  const changed: string[] = [];
  for (const { movementId, reps, loadKg, performedOn } of site.prs) {
    const movement = id(movementId);
    const pr = here.get(prKey(movement, reps));
    here.delete(prKey(movement, reps));
    if (!pr) missing.push(name(movement, reps));
    else if (!pr.loadKg.equals(Decimal.of(loadKg)) || pr.performedOn !== performedOn)
      changed.push(name(movement, reps));
  }
  for (const { movementId, reps } of here.values()) changed.push(name(movementId, reps)); // not on the site
  if (missing.length + changed.length === 0) return [];
  return [{ area: "prs", site: String(site.prs.length), here: String(size), unit: null, missing, changed }];
}

/**
 * The level of each skill, then its state. The tree of the app may be a later one than that of the site: a skill it no
 * longer has is compared by its stored level, and what is locked or available, which the tree decides, only when both
 * trees have the same skills.
 */
function skillDifferences(
  stored: Readonly<Record<string, number>>,
  site: SiteFigures,
  skills: SkillCatalogue,
): CopyDifference[] {
  const progress = newSkillProgress(skills, stored);
  const known = new Map(skills.all.map((skill) => [skill.key, skill]));
  const sameTree = skills.all.length === site.skills.length && site.skills.every(({ key }) => known.has(key));
  const missing: string[] = [];
  const changed: string[] = [];
  for (const { key, state, level } of site.skills) {
    const skill = known.get(key);
    const name = skill?.name ?? key;
    const kept = stored[key] ?? null;
    // No level is above the goal of its tree, and the goals may differ.
    const here = skill ? skillProgressLevelOf(progress, skill) : kept;
    if (level !== null && kept === null) missing.push(name);
    else if (kept !== level && here !== level) changed.push(name);
    else if (sameTree && skill && skillProgressStateOf(progress, skill) !== state) changed.push(name);
  }
  if (missing.length + changed.length === 0) return [];
  const achieved = site.skills.filter(({ state }) => state === "achieved").length;
  return [
    { area: "skills", site: String(achieved), here: String(progress.achieved.size), unit: null, missing, changed },
  ];
}

/** What the athlete noted here since a copy, or ever: a copy from the site would erase it. */
export interface Entries {
  readonly sessions: number;
  /** Sessions corrected, records, skills, weights and movements, each once. */
  readonly others: number;
  /** Sessions being typed, whenever they were begun: no copy brings one. */
  readonly drafts: number;
  /** A session is half done: the copy erases its progress. */
  readonly run: boolean;
}

/** All that a copy from the site would take away from this logbook. */
export interface Erased extends Entries {
  /** Sessions of the copy that the athlete deleted here: they come back. */
  readonly deletedSessions: number;
  /** Records, skills and weights of the copy, deleted here. */
  readonly deletedOthers: number;
  /**
   * Nights, workouts or weigh-ins that came here from other applications, or a workout that the athlete linked to a session
   * or put aside: a reading writes the same rows, so nothing tells how many of these there are.
   */
  readonly received: boolean;
}

export const erasesNothing = ({ sessions, others, drafts, run, deletedSessions, deletedOthers, received }: Erased) =>
  sessions + others + drafts + deletedSessions + deletedOthers === 0 && !run && !received;

/** The start of the ids (UUID version 7) of the rows made at an instant. */
const idAt = (instant: string) =>
  Date.parse(instant)
    .toString(16)
    .padStart(12, "0")
    .replace(/^(.{8})/, "$1-");

async function isRunning(database: Database): Promise<boolean> {
  for (const { sessionId } of await allRuns(database)) {
    if ((await database.query("select 1 from sessions where id = ?", sessionId)).length > 0) return true;
  }
  return false;
}

/**
 * Every table that holds something of the athlete's is counted here, or goes with one that is:
 * tests/site-copy/erased.test.ts fails on one that is not.
 */
export async function entriesSince(database: Database, copiedAt: string | null): Promise<Erased> {
  const since = copiedAt ?? "";
  // `changed_at` alone would also count what the app did by itself: a movement renamed by the catalogue, a PR announced.
  const later = "changed_at > ?1 and updated_at > ?1";
  const number = async (rows: string) =>
    Number((await database.query(`select count(*) as n from ${rows}`, since))[0]?.n);
  const others = [
    `sessions where ${later} and created_at <= ?1`,
    // Those of a session counted already go with it.
    `rep_max_records where ${later} and not exists (select 1 from sessions s
      where s.id = session_id and s.changed_at > ?1 and s.updated_at > ?1)`,
    `skill_achievements where ${later}`,
    `body_weights where ${later} and source is null`,
    "movements where changed_at > ?1 and created_at > ?1 and created_by_athlete_id is not null",
    // « Ignorer » a PR to attempt: one answer, at one rep count or at all those of the lift.
    "(select 1 from pr_attempt_dismissals where created_at > ?1 group by movement_id, created_at)",
    // Saved with the session that they are of, which is then counted already.
    `session_feelings where rated_at > ?1 and not exists (select 1 from sessions s
      where s.id = session_feelings.id and s.changed_at > ?1 and s.updated_at > ?1)`,
    // The settings of a new logbook are no entry.
    ...(copiedAt === null ? [] : ["athletes where changed_at > ?1"]),
  ];
  let sum = 0;
  for (const rows of others) sum += await number(rows);
  const drafts = (await database.all(sessionDrafts)).filter(({ id }) => draftKind(id) === "typed");
  // Of what came with the copy: one that was made here since, then deleted, is not on the site. The records of a session
  // that is deleted go in the same instant as it.
  const deleted = (rows: string) =>
    number(
      `deletions d where d.deleted_at > ?1 and substr(d.row_id, 1, 13) <= '${idAt(copiedAt ?? "1970-01-01")}' and ${rows}`,
    );
  const received = [
    ...["workouts", "nights", "wearable_records"].map((table) => `${table} where changed_at > ?1`),
    "body_weights where changed_at > ?1 and source is not null and weight_kg is not null",
  ];
  const cameSince = await Promise.all(received.map(number));
  return {
    sessions: await number(`sessions where ${later} and created_at > ?1`),
    others: sum,
    drafts: drafts.length,
    // One whose session has gone cannot be ended.
    run: await isRunning(database),
    deletedSessions: await deleted("d.table_name = 'sessions'"),
    deletedOthers:
      (await deleted(`(d.table_name in ('skill_achievements', 'body_weights')
        or (d.table_name = 'rep_max_records' and not exists (select 1 from deletions s
          where s.table_name = 'sessions' and s.deleted_at = d.deleted_at)))`)) +
      // A weigh-in that was received keeps its row, without its values.
      (await number(`body_weights where ${later} and source is not null and weight_kg is null`)),
    received: cameSince.some((rows) => rows > 0),
  };
}
