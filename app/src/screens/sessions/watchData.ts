import { timeZone } from "../../clock";
import type { Brand } from "../../connections/connections";
import type { Day } from "../../rules/days";
import type { SessionRow } from "../../rules/session-rows";
import { watchSource } from "../../rules/watch-texts";
import { workoutDismiss, workoutLink, workoutUnlink } from "../../rules/workout";
import type { MatchedSession } from "../../rules/workout-matching";
import {
  mayAwaitWorkout,
  type ProposableWorkout,
  WORKOUT_QUERIES_LIST_DAYS,
  workoutQueriesProposed,
  workoutQueriesWindow,
} from "../../rules/workout-queries";
import { type Database, save } from "../../storage/database";
import type { Row } from "../../storage/sqlite";
import { brandReadings, type Kind, sessions, workouts } from "../../storage/tables";

// The workouts of the watch that may go with a session: what the pages read of them, and what they change.

/** A workout as a proposal or the list shows it: everything but its samples, which take long to read. */
export interface ShownWorkout extends ProposableWorkout {
  readonly sport: string;
  readonly durationSeconds: number;
  readonly averageHeartRate: number | null;
  readonly distanceMeters: number | null;
  readonly device: string | null;
  /** 1 with its zones, else null. */
  readonly zoneSeconds: number | null;
}

const orNull = <T>(value: Row[string] | undefined) => (value ?? null) as T | null;

const shownWorkouts: Pick<Kind<ShownWorkout>, "read"> = {
  async read(query, where, values) {
    const rows = await query(
      `select id, provider, sport, starts_at, ends_at, duration_seconds, average_heart_rate, distance_meters, device,
        session_id, dismissed_session_id, case when zone_seconds is null then null else 1 end as zones
        from workouts where ${where}`,
      values,
    );
    return rows.map((row) => ({
      id: String(row.id),
      provider: String(row.provider),
      sport: String(row.sport),
      startsAt: String(row.starts_at),
      endsAt: String(row.ends_at),
      durationSeconds: Number(row.duration_seconds),
      averageHeartRate: orNull<number>(row.average_heart_rate),
      distanceMeters: orNull<number>(row.distance_meters),
      device: orNull<string>(row.device),
      sessionId: orNull<string>(row.session_id),
      dismissedSessionId: orNull<string>(row.dismissed_session_id),
      zoneSeconds: orNull<number>(row.zones),
    }));
  },
};

const matched: Pick<Kind<MatchedSession>, "read"> = {
  async read(query, where, values) {
    const rows = await query(
      `select id, performed_on, performed_at, duration_seconds, is_planned from sessions where ${where}`,
      values,
    );
    return rows.map((row) => ({
      id: String(row.id),
      performedOn: String(row.performed_on),
      performedAt: String(row.performed_at),
      durationSeconds: orNull<number>(row.duration_seconds),
      isPlanned: row.is_planned === 1,
    }));
  },
};

export interface ConnectedWatch {
  readonly brand: Extract<Brand, "polar">;
  /** « Polar ». */
  readonly name: string;
}

/**
 * The watch connected; null without one, and then nothing is offered. A scale is not a watch. The logbook keeps where
 * the reading of a brand is until the athlete disconnects it.
 */
export async function connectedWatch(data: Database): Promise<ConnectedWatch | null> {
  const [watch] = await data.all(brandReadings, "id = 'polar'");
  return watch ? { brand: "polar", name: watchSource("polar", null) } : null;
}

export interface Proposals {
  /** « Polar »; null without a watch. */
  readonly watch: string | null;
  /** The workout proposed to each session that gets one, by its id. */
  readonly proposed: Readonly<Record<string, ShownWorkout>>;
  /** A session shown may still receive its workout: the watch is to be asked. */
  readonly awaited: boolean;
}

/** What is proposed to the done sessions among these, as their cards or their page show them. */
export async function readProposals(data: Database, rows: readonly SessionRow[], today: Day): Promise<Proposals> {
  const done = rows.filter(({ session }) => !session.isPlanned);
  const watch = done.length > 0 ? await connectedWatch(data) : null;
  if (watch === null) return { watch, proposed: {}, awaited: false };
  const days = done.map(({ session }) => session.performedOn).sort();
  const [first = today] = days;
  const last = days.at(-1) ?? today;
  const zone = timeZone();
  const { from, to, after, before } = workoutQueriesWindow(first, last, zone);
  const near = await data.all(
    shownWorkouts,
    `(starts_at >= ? and starts_at <= ?) or
      session_id in (select id from sessions where performed_on >= ? and performed_on <= ?)`,
    after,
    before,
    from,
    to,
  );
  // Without a free workout, there is nothing to propose.
  const around = near.some(({ sessionId }) => sessionId === null)
    ? await data.all(matched, "performed_on >= ? and performed_on <= ?", from, to)
    : [];
  const proposed = workoutQueriesProposed(around, near, first, last, zone);
  const awaited = done.some(
    ({ session, watch: linked }) => !proposed[session.id] && mayAwaitWorkout(session, linked !== null, today),
  );
  return { watch: watch.name, proposed, awaited };
}

/** The workouts linked to no session that started since the day before the last 30, for the list to filter. */
export async function readFreeWorkouts(data: Database, now: Date): Promise<readonly ShownWorkout[]> {
  const since = new Date(now.getTime() - (WORKOUT_QUERIES_LIST_DAYS + 1) * 86_400_000).toISOString();
  return data.all(shownWorkouts, "session_id is null and starts_at >= ?", since);
}

/** « Associer »: the workout to the done session, when neither is linked yet. Nothing else changes in the session. */
export const linkWorkout = (data: Database, workoutId: string, sessionId: string) =>
  data.changeIn(data.logbook.get(), async (read) => {
    const [workout] = await read(workouts, "id = ?", workoutId);
    const [session] = await read(sessions, "id = ? and is_planned = 0", sessionId);
    const taken = await read(shownWorkouts, "session_id = ?", sessionId);
    const linked = workout && session && taken.length === 0 ? workoutLink(workout, sessionId) : null;
    return linked ? [save(workouts, linked)] : [];
  });

/** « Ignorer »: the proposal is not made again to that session; the workout stays in the list. */
export const ignoreWorkout = (data: Database, workoutId: string, sessionId: string) =>
  data.changeIn(data.logbook.get(), async (read) => {
    const [workout] = await read(workouts, "id = ?", workoutId);
    return workout ? [save(workouts, workoutDismiss(workout, sessionId))] : [];
  });

/** « Dissocier »: deletes nothing, also after the watch was disconnected. */
export const unlinkWorkout = (data: Database, sessionId: string) =>
  data.changeIn(data.logbook.get(), async (read) => {
    const [workout] = await read(workouts, "session_id = ?", sessionId);
    const unlinked = workout && workoutUnlink(workout);
    return unlinked ? [save(workouts, unlinked)] : [];
  });
