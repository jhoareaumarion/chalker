import type { Night } from "../rules/night";
import type { Workout } from "../rules/workout";
import { type Change, type Database, save } from "../storage/database";
import { bodyWeights, brandReadings, nights, type WearableRecord, wearableRecords, workouts } from "../storage/tables";
import { deletionsOf, idsIn, isUntouched } from "./compare";

// The nights, workouts and weigh-ins that only the logbook left behind has: they were read from Polar or Withings, by the
// site or by this phone, and the brand may no longer give them.

/**
 * What puts in `to` what `from` alone has received. One that `to` has by itself is there under another id: it is known by
 * what the brand says of it, as src/readings/ does. One that was deleted in `to` does not come back.
 *
 * `base` is when `from` was itself copied from the site that `to` is a fresh copy of: what came then, was not touched
 * since and is not in `to` was taken away on the site.
 */
export async function receivedChanges(
  from: Database,
  to: Database,
  base: string | null = null,
): Promise<readonly Change[]> {
  const gone = new Set((await deletionsOf(to)).keys());
  if (base !== null) {
    for (const table of ["workouts", "nights", "wearable_records", "body_weights"])
      for (const { id, changed_at } of await from.query(`select id, changed_at from ${table}`))
        if (isUntouched(String(changed_at), base)) gone.add(`${table} ${id}`);
  }
  const isGone = (table: string, id: string) => gone.has(`${table} ${id}`);
  const keys = async (database: Database, sql: string) =>
    new Set((await database.query(sql)).flatMap((row) => Object.values(row).map(String)));

  const workoutKeys = await keys(to, "select provider || source_id, provider || starts_at from workouts");
  const nightsThere = await to.all(nights);
  const weighIns = await keys(to, "select source || source_at from body_weights where source is not null");
  const recordKeys = await keys(to, "select provider || kind || source_id from wearable_records");
  const sessionIds = await keys(to, "select id from sessions");
  const linked = await keys(to, "select session_id from workouts where session_id is not null");

  /** Those that `to` has otherwise: what the watch sent of them stays behind too. */
  const known = new Set<string>();
  const changes: Change[] = [];

  const alone: string[] = [];
  for (const { id, provider, sourceId, startsAt } of await from.all(workoutNames)) {
    if (workoutKeys.has(provider + sourceId) || workoutKeys.has(provider + startsAt) || isGone("workouts", id))
      known.add(`${provider}workout${sourceId}`);
    else alone.push(id);
  }
  for await (const workout of inGroups(from, alone)) {
    // A session that is not in `to`, or that has its workout.
    const { sessionId, dismissedSessionId } = workout;
    const session = sessionId !== null && sessionIds.has(sessionId) && !linked.has(sessionId) ? sessionId : null;
    if (session) linked.add(session);
    const dismissed = dismissedSessionId !== null && sessionIds.has(dismissedSessionId) ? dismissedSessionId : null;
    changes.push(save(workouts, { ...workout, sessionId: session, dismissedSessionId: dismissed }));
  }

  for (const night of await from.all(nights)) {
    if (nightsThere.some((one) => isSameNight(one, night)) || isGone("nights", night.id)) {
      for (const sourceId of night.sourceIds) known.add(`${night.provider}night${sourceId}`);
    } else changes.push(save(nights, night));
  }

  for (const weight of await from.all(bodyWeights, "source is not null and weight_kg is not null")) {
    if (!weighIns.has(`${weight.source}${weight.sourceAt}`) && !isGone("body_weights", weight.id))
      changes.push(save(bodyWeights, weight));
  }

  const missing = (await from.all(recordNames)).filter(({ id, provider, kind, sourceId }) => {
    const key = provider + kind + sourceId;
    return !recordKeys.has(key) && !known.has(key) && !isGone("wearable_records", id);
  });
  for (const record of await from.all(wearableRecords, ...idsIn(missing.map(({ id }) => id))))
    changes.push(save(wearableRecords, record));

  // Where the reading of each brand is: without it, the app would no longer know that it is connected.
  const readings = new Set((await to.all(brandReadings)).map(({ id }) => id));
  for (const reading of await from.all(brandReadings))
    if (!readings.has(reading.id)) changes.push(save(brandReadings, reading));
  return changes;
}

/** In the order of `ids`. One query for each would take a minute for 1,500 of them; one for all could hold years of heart rates. */
async function* inGroups(from: Database, ids: readonly string[]): AsyncGenerator<Workout> {
  for (let start = 0; start < ids.length; start += 100) {
    const group = ids.slice(start, start + 100);
    const found = new Map((await from.all(workouts, ...idsIn(group))).map((workout) => [workout.id, workout]));
    for (const id of group) {
      const workout = found.get(id);
      if (workout) yield workout;
    }
  }
}

/** Of one day, or that overlap: the brand may have corrected its day since. */
const isSameNight = (a: Night, b: Night) =>
  a.provider === b.provider && (a.wakeDate === b.wakeDate || (a.startsAt < b.endsAt && a.endsAt > b.startsAt));

type RecordName = Pick<WearableRecord, "id" | "provider" | "kind" | "sourceId">;

/** Without what makes them large. */
const names = <T extends object>(table: string, columns: Readonly<Record<keyof T & string, string>>) => ({
  read: async (
    query: (sql: string, values: readonly never[]) => Promise<readonly Readonly<Record<string, unknown>>[]>,
  ): Promise<readonly T[]> => {
    const all = Object.entries(columns).map(([name, column]) => `${column} as "${name}"`);
    return (await query(`select ${all.join(", ")} from ${table}`, [])) as readonly T[];
  },
});

const workoutNames = names<{ id: string; provider: string; sourceId: string; startsAt: string }>("workouts", {
  id: "id",
  provider: "provider",
  sourceId: "source_id",
  startsAt: "starts_at",
});

const recordNames = names<RecordName>("wearable_records", {
  id: "id",
  provider: "provider",
  kind: "kind",
  sourceId: "source_id",
});
