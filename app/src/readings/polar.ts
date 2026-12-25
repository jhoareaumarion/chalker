import type { Day } from "../rules/days";
import { type JsonObject, jsonList, jsonObject, jsonOf, jsonSame, jsonText } from "../rules/json-values";
import type { Night } from "../rules/night";
import { nightDrawingDraw, nightDrawingRead, nightDrawingWakeDate, type SleepSession } from "../rules/night-drawing";
import { type PolarNight, polarNightsDate, polarNightsKept, polarNightsRead } from "../rules/polar-nights";
import { polarWorkoutsDraw, polarWorkoutsStart } from "../rules/polar-workouts";
import { WEARABLE_RECORD_NIGHT, WEARABLE_RECORD_POLAR, WEARABLE_RECORD_WORKOUT } from "../rules/wearable-record";
import type { Workout } from "../rules/workout";
import { type Change, type Read, remove, save } from "../storage/database";
import { newId } from "../storage/ids";
import { type Kind, nights, type WearableRecord, wearableRecords, workouts } from "../storage/tables";
import { type BrandAnswer, ReadingStopped } from "./brand";
import type { Counts, Reader } from "./reading";

/**
 * The nights of Polar, then its workouts. It gives the last 28 days of the ones and 30 of the others, all at once and
 * without a cursor: what is not in the archive is new, and what is not the same there was corrected.
 */
export async function readPolar(reader: Reader): Promise<null> {
  const cut = await readNights(reader).then(
    () => null,
    (error: unknown) => {
      // A person who gives their workouts and not their nights still has their workouts.
      if (error instanceof ReadingStopped && (error.why === "partial" || error.why === "malformed")) return error;
      throw error;
    },
  );
  await readWorkouts(reader);
  if (cut !== null) throw cut;
  return null;
}

/** The body of a list, null when Polar has none: the documentation shows neither, Open Wearables takes both for that. */
async function list(reader: Reader, path: string): Promise<unknown> {
  const answer = await reader.ask(path, {}, 404);
  return answer.status === 404 || answer.status === 204 ? null : json(answer);
}

function json({ body }: BrandAnswer): unknown {
  const value = jsonOf(body);
  if (value === undefined) throw new ReadingStopped("malformed");
  return value;
}

/** The items of a list, `under` a name or not. */
function items(answer: unknown, under?: string): readonly unknown[] {
  if (answer === null) return [];
  const all = jsonList(under === undefined ? answer : jsonObject(answer)?.[under]);
  if (all === null) throw new ReadingStopped("malformed");
  return all;
}

// The nights.

interface ReceivedNight {
  readonly date: Day;
  readonly night: PolarNight;
  readonly session: SleepSession;
}

async function readNights(reader: Reader) {
  const sleeps = items(await list(reader, "/v3/users/sleep"), "nights").map(jsonObject);
  // Before anything is written: a night without its RMSSD would be half of one.
  const recharges = new Map(
    items(await list(reader, "/v3/users/nightly-recharge"), "recharges")
      .map(jsonObject)
      .map((recharge) => [polarNightsDate(recharge), recharge]),
  );
  await reader.change(async (read, counts) => {
    const dates = sleeps.map(polarNightsDate).filter((date) => date !== null);
    const archived = new Map(
      (
        await read(
          wearableRecords,
          `provider = ? and kind = ? and source_id in (${dates.map(() => "?").join()})`,
          WEARABLE_RECORD_POLAR,
          WEARABLE_RECORD_NIGHT,
          ...dates,
        )
      ).map((record) => [record.sourceId, record]),
    );
    const received = new Map<Day, ReceivedNight>();
    for (const sleep of sleeps) {
      const date = polarNightsDate(sleep);
      const former = polarNightsKept(archived.get(date ?? "")?.data ?? "");
      // A recharge that was given and no longer is does not take the RMSSD away.
      const night = sleep && { sleep, recharge: recharges.get(date) ?? former?.recharge ?? null };
      const sleepRead = night && polarNightsRead(night);
      const session = sleepRead && nightDrawingRead(sleepRead);
      if (date === null || night === null || session === null) counts.unread++;
      else received.set(date, { date, night, session });
    }
    return put([...received.values()], archived, read, counts, reader.zone);
  });
}

/** The changes that put the received nights in the logbook: none for those that are there as they come. */
async function put(
  received: readonly ReceivedNight[],
  archived: ReadonlyMap<string, WearableRecord>,
  read: Read,
  counts: Counts,
  zone: string,
): Promise<readonly Change[]> {
  const listed = new Set(received.map(({ date }) => date));
  const removals = new Map<string, Change>();
  const saved: Change[] = [];
  const taken = new Set<string>();
  const byWakeDate = new Map<Day, ReceivedNight[]>();
  for (const night of received) {
    const wakeDate = nightDrawingWakeDate(night.session, zone);
    byWakeDate.set(wakeDate, [...(byWakeDate.get(wakeDate) ?? []), night]);
  }
  for (const [wakeDate, group] of byWakeDate) {
    const drawn = nightDrawingDraw(
      WEARABLE_RECORD_POLAR,
      wakeDate,
      group.map(({ session }) => session),
      newId,
    );
    const dates = new Set(group.map(({ date }) => date));
    // What the logbook has of that night: read before, copied from the site under an identifier that is not Polar's, or
    // under another date that Polar has since corrected.
    const former = (
      await read(
        nights,
        "provider = ? and (wake_date = ? or (starts_at < ? and ends_at > ?))",
        WEARABLE_RECORD_POLAR,
        wakeDate,
        drawn.endsAt,
        drawn.startsAt,
      )
    ).filter((night) => !night.sourceIds.some((id) => listed.has(id) && !dates.has(id)));
    const known = group.every(({ date, night }) => {
      const record = archived.get(date);
      return record !== undefined && jsonSame(jsonOf(record.data), night);
    });
    if (known && former.length > 0) continue;
    const [only] = former;
    if (only && former.length === 1 && isCopied(only) && saysTheSame(only, drawn)) continue;

    for (const night of former) {
      removals.set(night.id, remove(nights, night.id));
      for (const sourceId of night.sourceIds.filter((id) => !dates.has(id))) {
        const [record] = await read(
          wearableRecords,
          "provider = ? and kind = ? and source_id = ?",
          WEARABLE_RECORD_POLAR,
          WEARABLE_RECORD_NIGHT,
          sourceId,
        );
        if (record) removals.set(record.id, remove(wearableRecords, record.id));
      }
    }
    for (const { date, night, session } of group) {
      saved.push(
        save(wearableRecords, {
          id: archived.get(date)?.id ?? newId(),
          provider: WEARABLE_RECORD_POLAR,
          kind: WEARABLE_RECORD_NIGHT,
          sourceId: date,
          startsAt: new Date(session.start).toISOString(),
          fetchedAt: new Date().toISOString(),
          data: JSON.stringify(night),
        }),
      );
    }
    // The row keeps its id: the night of that day first.
    const row = former.toSorted((a, b) => Number(b.wakeDate === wakeDate) - Number(a.wakeDate === wakeDate));
    const id = row.find((night) => !taken.has(night.id))?.id ?? drawn.id;
    taken.add(id);
    saved.push(save(nights, { ...drawn, id }));
    if (former.length === 0) counts.nights++;
    else counts.corrected++;
  }
  // All that goes first: a night may take the day that another one leaves.
  return [...removals.values(), ...saved];
}

/** From the site: its identifiers are not days. */
const isCopied = (night: Night) => night.sourceIds.every((id) => polarNightsDate({ date: id }) === null);

/**
 * Whether a night copied from the site, which read it from Polar through another service, needs nothing more. Its heart
 * rate may differ a little: that service adds samples of its own.
 */
function saysTheSame(copied: Night, drawn: Night): boolean {
  const near = (a: string, b: string) => Math.abs(Date.parse(a) - Date.parse(b)) <= 1000;
  return (
    near(copied.startsAt, drawn.startsAt) &&
    near(copied.endsAt, drawn.endsAt) &&
    (drawn.meanRmssd === null || Math.abs(drawn.meanRmssd - (copied.meanRmssd ?? 0)) < 0.5) &&
    (drawn.meanHeartRate === null || copied.meanHeartRate !== null)
  );
}

// The workouts.

/** What the list says of an exercise, and that a correction may change. */
const CORRECTED = [
  "start_time",
  "start_time_utc_offset",
  "duration",
  "distance",
  "heart_rate",
  "sport",
  "detailed_sport_info",
] as const;

interface ListedExercise {
  readonly id: string;
  readonly startsAt: string;
  readonly exercise: JsonObject;
}

async function readWorkouts(reader: Reader) {
  const all = items(await list(reader, "/v3/exercises")).map((item) => listed(jsonObject(item), reader.zone));
  const exercises = all.filter((exercise) => exercise !== null);
  const ids = new Set(exercises.map(({ id }) => id));
  let known: ReadonlySet<ListedExercise> = new Set();
  await reader.change(async (read, counts) => {
    counts.unread += all.length - exercises.length;
    const marks = exercises.map(() => "?").join();
    const archived = await read(
      summaries,
      `provider = ? and kind = ? and (source_id in (${marks}) or starts_at in (${marks}))`,
      WEARABLE_RECORD_POLAR,
      WEARABLE_RECORD_WORKOUT,
      ...exercises.map(({ id }) => id),
      ...exercises.map(({ startsAt }) => startsAt),
    );
    known = new Set(exercises.filter((exercise) => isKnown(exercise, sameOf(exercise, ids, archived))));
    return [];
  });
  // One at a time, written as it comes: a cut leaves those that came, whole.
  for (const exercise of exercises) if (!known.has(exercise)) await readWorkout(reader, exercise, ids);
}

/** The archive without what makes it large. */
const summaries: Pick<Kind<Pick<WearableRecord, "sourceId" | "startsAt" | "data">>, "read"> = {
  read: async (query, where, values) =>
    (
      await query(
        `select source_id, starts_at, json_remove(data, '$.samples', '$.heart_rate_zones') as data
        from wearable_records where ${where}`,
        values,
      )
    ).map((row) => ({ sourceId: String(row.source_id), startsAt: String(row.starts_at), data: String(row.data) })),
};

/** Whether the archive has it as the list says it. What one of the two does not say is no correction. */
function isKnown({ exercise }: ListedExercise, record: Pick<WearableRecord, "data"> | null): boolean {
  const archived = jsonObject(jsonOf(record?.data ?? ""));
  if (archived === null) return false;
  const both = CORRECTED.filter((name) => Object.hasOwn(archived, name) && Object.hasOwn(exercise, name));
  return both.every((name) => jsonSame(archived[name], exercise[name]));
}

/** Its identifier goes in an address: the phone asks for no other form. */
const EXERCISE_ID = /^[\w-]{1,64}$/;

function listed(exercise: JsonObject | null, zone: string): ListedExercise | null {
  const id = jsonText(exercise?.id);
  const startsAt = exercise && polarWorkoutsStart(exercise, zone);
  return exercise && id && EXERCISE_ID.test(id) && startsAt ? { id, startsAt, exercise } : null;
}

/** With its zones and samples, which the list does not give. */
async function readWorkout(reader: Reader, { id, startsAt }: ListedExercise, ids: ReadonlySet<string>) {
  const answer = await reader.ask(`/v3/exercises/${id}`, { samples: "true", zones: "true" }, 404);
  if (answer.status === 404) return; // deleted since the list
  const exercise = jsonObject(jsonOf(answer.body));
  await reader.change(async (read, counts) => {
    if (exercise === null) {
      counts.unread++;
      return [];
    }
    // Not asked for; never kept, should it come all the same.
    const { route: _, ...withoutRoute } = exercise;
    const start = polarWorkoutsStart(exercise, reader.zone) ?? startsAt;
    const where = "provider = ? and (source_id = ? or starts_at = ?)";
    const former = [WEARABLE_RECORD_POLAR, id, startsAt] as const;
    const records = await read(wearableRecords, `${where} and kind = ?`, ...former, WEARABLE_RECORD_WORKOUT);
    const record = sameOf({ id, startsAt }, ids, records);
    const workout = sameOf({ id, startsAt }, ids, await read(workouts, where, ...former));
    const data = JSON.stringify(withoutRoute);
    const drawn = polarWorkoutsDraw(data, id, start, newId);
    if (drawn === null) counts.unread++;
    else if (workout === null) counts.workouts++;
    else if (record === null || !jsonSame(jsonOf(record.data), withoutRoute)) counts.corrected++;
    return [
      save(wearableRecords, {
        id: record?.id ?? newId(),
        provider: WEARABLE_RECORD_POLAR,
        kind: WEARABLE_RECORD_WORKOUT,
        sourceId: id,
        startsAt: start,
        fetchedAt: new Date().toISOString(),
        data,
      }),
      ...(drawn === null ? [] : [save(workouts, workout === null ? drawn : redrawn(workout, drawn))]),
    ];
  });
}

/** What the watch says, with what the athlete did of it. */
const redrawn = (workout: Workout, drawn: Workout): Workout => ({
  ...drawn,
  id: workout.id,
  device: drawn.device ?? workout.device,
  sessionId: workout.sessionId,
  dismissedSessionId: workout.dismissedSessionId,
});

/**
 * What the logbook has of an exercise: under its identifier, else begun at the same instant under one that Polar does
 * not list, since it is not said that two applications are given the same one.
 */
const sameOf = <T extends { readonly sourceId: string; readonly startsAt: string }>(
  { id, startsAt }: Pick<ListedExercise, "id" | "startsAt">,
  ids: ReadonlySet<string>,
  rows: readonly T[],
): T | null =>
  rows.find((row) => row.sourceId === id) ??
  rows.find((row) => row.startsAt === startsAt && !ids.has(row.sourceId)) ??
  null;
