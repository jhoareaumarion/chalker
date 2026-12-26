import { addDays, type Day } from "./days";
import { localTime } from "./local-time";
import type { Session } from "./session";
import { compareText } from "./strings";
import type { Workout } from "./workout";
import { type MatchedSession, workoutMatchingProposals, workoutMatchingStart } from "./workout-matching";

// WorkoutQueries.cs: which sessions and workouts are read to propose one, and what is done with them. Nothing here says
// whether a watch app is connected: without one, the screens ask for no proposal.

/** What of a workout says to which session it goes, and whether it can still go to one. */
export type ProposableWorkout = Pick<
  Workout,
  "id" | "provider" | "startsAt" | "endsAt" | "sessionId" | "dismissedSessionId"
> & { readonly zoneSeconds: unknown };

/** Around a session, the days read: it lasts a day at most, and a workout overlaps it on either side. */
const DAYS = 2;

/** How far back the workouts to associate go. */
export const WORKOUT_QUERIES_LIST_DAYS = 30;

/** What to read of the database to propose workouts to the sessions of some days. */
export interface WorkoutWindow {
  /** The sessions of these days, these included. */
  readonly from: Day;
  readonly to: Day;
  /** The workouts that start between these instants in UTC, these included; and those linked to the sessions read. */
  readonly after: string;
  readonly before: string;
}

export function workoutQueriesWindow(first: Day, last: Day, zone: string): WorkoutWindow {
  const from = addDays(first, -DAYS);
  const to = addDays(last, DAYS);
  const midnight = (day: Day) => workoutMatchingStart({ performedOn: day, performedAt: "00:00:00" }, zone);
  return { from, to, after: midnight(from), before: midnight(addDays(to, 1)) };
}

/**
 * The workout proposed to each done session from a day to another, by the id of the session. The sessions around them are
 * read too, since one that is closer to a workout takes it. `run` takes the place of the session of its id.
 */
export function workoutQueriesProposed<W extends ProposableWorkout = Workout>(
  sessions: readonly MatchedSession[],
  workouts: readonly W[],
  first: Day,
  last: Day,
  zone: string,
  run: MatchedSession | null = null,
): Readonly<Record<string, W>> {
  const { from, to, after, before } = workoutQueriesWindow(first, last, zone);
  const read = sessions.filter((s) => s.performedOn >= from && s.performedOn <= to && s.id !== run?.id);
  if (run) read.push(run);
  const ids = new Set(read.map((s) => s.id));
  const around = workouts.filter(
    (w) =>
      (Date.parse(w.startsAt) >= Date.parse(after) && Date.parse(w.startsAt) <= Date.parse(before)) ||
      (w.sessionId !== null && ids.has(w.sessionId)),
  );
  const proposals = workoutMatchingProposals(
    read,
    around.map((w) => ({ ...w, hasZones: w.zoneSeconds !== null })),
    zone,
  );
  return Object.fromEntries(
    read
      .filter((s) => s.performedOn >= first && s.performedOn <= last)
      .flatMap((s) => {
        const workout = around.find((w) => w.id === proposals[s.id]);
        return workout ? [[s.id, workout]] : [];
      }),
  );
}

/** The workout to offer at the end of a run: the one that the plan would be proposed once done as it was run. */
export function workoutQueriesRun(
  sessionId: string,
  started: Date,
  ended: Date,
  sessions: readonly MatchedSession[],
  workouts: readonly Workout[],
  zone: string,
): Workout | null {
  const { day, time } = localTime(started, zone);
  const seconds = (ended.getTime() - started.getTime()) / 1000;
  const run: MatchedSession = {
    id: sessionId,
    performedOn: day,
    performedAt: `${time.slice(0, 5)}:00`,
    durationSeconds: seconds > 0 && seconds <= 86_400 ? Math.trunc(seconds) : null,
    isPlanned: false,
  };
  return workoutQueriesProposed(sessions, workouts, day, day, zone, run)[sessionId] ?? null;
}

/** The workouts linked to no session, of the last 30 days, newest first. */
export function workoutQueriesUnlinked<W extends Pick<Workout, "id" | "startsAt" | "sessionId">>(
  workouts: readonly W[],
  now: Date,
): readonly W[] {
  const since = now.getTime() - WORKOUT_QUERIES_LIST_DAYS * 86_400_000;
  return workouts
    .filter((w) => w.sessionId === null && Date.parse(w.startsAt) >= since)
    .sort((a, b) => Date.parse(b.startsAt) - Date.parse(a.startsAt) || compareText(a.id, b.id));
}

/**
 * Pages/Sessions/Index.cshtml.cs, `MayAwaitWorkout`: the workout of a done session may still arrive, so that its screen
 * asks the watch at once. Not for a session at 00:00, which is never proposed one.
 */
export const mayAwaitWorkout = (
  session: Pick<Session, "isPlanned" | "performedOn" | "performedAt">,
  isLinked: boolean,
  today: Day,
): boolean =>
  !session.isPlanned &&
  !isLinked &&
  session.performedAt !== "00:00:00" &&
  session.performedOn >= addDays(today, -WORKOUT_QUERIES_LIST_DAYS);
