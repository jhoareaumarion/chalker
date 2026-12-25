import { Decimal } from "../rules/decimal";
import type { Database } from "../storage/database";
import {
  achievements,
  bodyWeights,
  dismissals,
  type Kind,
  movements,
  nights,
  records,
  sessionFeelings,
  sessions,
  type WearableRecord,
  wearableRecords,
  workouts,
} from "../storage/tables";

// The readable copy of the athlete's data, for reading it elsewhere: docs/reference/readable-copy.md. It is not read
// back by the app. What it holds is named here, table by table: tests/files/readable.test.ts fails on one that is not.

export const FORMAT = 1;

/** About how long a piece is, in characters: the phone is given the file piece by piece. */
const PIECE = 1 << 19;
/** What a watch sent takes time to read: that many at once. */
const BATCH = 100;

const lists: Readonly<Record<string, Kind<unknown>>> = {
  movements,
  sessions,
  sessionFeelings,
  records,
  prAttemptDismissals: dismissals,
  skillAchievements: achievements,
  bodyWeights,
  workouts,
  nights,
};

/** Decimals are numbers, as they are read by other programs: those of the app are short enough to stay exact. */
function asNumbers(this: Record<string, unknown>, key: string, value: unknown) {
  return this[key] instanceof Decimal ? Number(String(this[key])) : value;
}

const text = (value: unknown) => JSON.stringify(value, asNumbers, 2);

const asSent = ({ data, ...record }: WearableRecord) => ({ ...record, data: JSON.parse(data) as unknown });

async function pieces(database: Database, exportedAt: string): Promise<string[]> {
  const all: string[] = [];
  let piece = "";
  const add = (more: string) => {
    piece += more;
    if (piece.length < PIECE) return;
    all.push(piece);
    piece = "";
  };
  const list = (values: readonly unknown[], first: boolean) =>
    values.forEach((value, at) => {
      add(`${first && at === 0 ? "" : ","}\n${text(value)}`);
    });

  add(`{\n"format": "chalker",\n"version": ${FORMAT},\n"exportedAt": ${text(exportedAt)},\n`);
  add(`"athlete": ${text(await database.athlete())}`);
  for (const [name, kind] of Object.entries(lists)) {
    add(`,\n"${name}": [`);
    list(await database.all(kind), true);
    add("\n]");
  }
  add(`,\n"watchData": [`);
  const ids = (await database.query("select id from wearable_records order by starts_at, id")).map(({ id }) =>
    String(id),
  );
  for (let at = 0; at < ids.length; at += BATCH) {
    const some = ids.slice(at, at + BATCH);
    const found = await database.all(wearableRecords, `id in (${some.map(() => "?").join()})`, ...some);
    list(found.map(asSent), at === 0);
  }
  add("\n]\n}\n");
  all.push(piece);
  return all;
}

/** All of it as it is at one moment: read again when something changes meanwhile. */
export async function readableCopy(database: Database, exportedAt: string): Promise<readonly string[]> {
  for (;;) {
    const before = database.changes.get();
    const all = await pieces(database, exportedAt);
    if (database.changes.get() === before) return all;
  }
}
