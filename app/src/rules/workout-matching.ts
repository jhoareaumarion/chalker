import type { Day } from "./days";
import { localTime } from "./local-time";
import { compareText } from "./strings";

// WorkoutMatching.cs: which workout is proposed to which done session. The athlete confirms; nothing is stored.

/** A session as the matching sees it: its day and its time on the clock of the athlete. */
export interface MatchedSession {
  readonly id: string;
  readonly performedOn: Day;
  /** "18:30:00". */
  readonly performedAt: string;
  readonly durationSeconds: number | null;
  readonly isPlanned: boolean;
}

export interface MatchedWorkout {
  readonly id: string;
  readonly startsAt: string;
  readonly endsAt: string;
  readonly sessionId: string | null;
  readonly dismissedSessionId: string | null;
  readonly provider: string;
  /** It has its heart rate zones. */
  readonly hasZones: boolean;
}

const SECOND = 1000;
const MINUTE = 60 * SECOND;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;

/** The span of a session without a duration, in milliseconds. */
export const WORKOUT_MATCHING_DEFAULT_DURATION = 2 * HOUR;

/** How far a session is widened on each side, in milliseconds. */
export const WORKOUT_MATCHING_MARGIN = 30 * MINUTE;

interface Span {
  readonly start: number;
  readonly end: number;
}

/**
 * The id of the workout proposed to each session that gets one. A free workout goes to the closest session it overlaps,
 * widened by 30 minutes, then a session keeps the closest of its workouts; within the same minute, one with its zones.
 * Never for a plan, a session at 00:00 (of unknown time), a linked one or a dismissed proposal; nor for the record that
 * another watch made of a linked workout, unless it overlaps this session as much as the linked one.
 */
export function workoutMatchingProposals(
  sessions: readonly MatchedSession[],
  workouts: readonly MatchedWorkout[],
  zone: string,
): Readonly<Record<string, string>> {
  const all = workouts.map((w) => ({ ...w, start: Date.parse(w.startsAt), end: Date.parse(w.endsAt) }));
  const linked = new Set(all.map((w) => w.sessionId));
  const known = sessions.map((s) => {
    const start = Date.parse(workoutMatchingStart(s, zone));
    const lasts = s.durationSeconds !== null && s.durationSeconds > 0 ? s.durationSeconds * SECOND : null;
    return { ...s, start, end: start + (lasts ?? WORKOUT_MATCHING_DEFAULT_DURATION) };
  });
  const candidates = known
    .filter((s) => !s.isPlanned && s.performedAt !== "00:00:00" && !linked.has(s.id))
    .sort((a, b) => a.start - b.start || compareText(a.id, b.id));

  // How much of a session that the workout of another watch is linked to was recorded by this one too.
  const recorded = (w: (typeof all)[number]) => {
    const twins = all.filter(
      (o) => o.sessionId !== null && o.provider !== w.provider && o.start < w.end && o.end > w.start,
    );
    const theirs = new Set(twins.map((o) => o.sessionId));
    return Math.max(0, ...known.filter((s) => theirs.has(s.id)).map((s) => shared(w, s)));
  };

  const chosen = all.flatMap((workout) => {
    if (workout.sessionId !== null) return [];
    const least = recorded(workout);
    const [closest] = candidates
      .filter((s) => s.id !== workout.dismissedSessionId && overlaps(workout, s) && shared(workout, s) >= least)
      .map((s) => ({ sessionId: s.id, distance: Math.abs(workout.start - s.start) }))
      .sort((a, b) => a.distance - b.distance);
    return closest ? [{ ...closest, workout }] : [];
  });
  chosen.sort(
    (a, b) =>
      Math.trunc(a.distance / MINUTE) - Math.trunc(b.distance / MINUTE) ||
      Number(b.workout.hasZones) - Number(a.workout.hasZones) ||
      a.distance - b.distance ||
      a.workout.start - b.workout.start ||
      compareText(a.workout.id, b.workout.id),
  );
  const proposals = new Map<string, string>();
  for (const { sessionId, workout } of chosen) {
    if (!proposals.has(sessionId)) proposals.set(sessionId, workout.id);
  }
  return Object.fromEntries(proposals);
}

/** The time in common, without the margin. */
const shared = (a: Span, b: Span) => Math.max(0, Math.min(a.end, b.end) - Math.max(a.start, b.start));

const overlaps = (workout: Span, session: Span) =>
  workout.start < session.end + WORKOUT_MATCHING_MARGIN && workout.end > session.start - WORKOUT_MATCHING_MARGIN;

/** The zones whose clocks go back for the winter, or for Ramadan, from what is their standard time. */
const STANDARD_IS_AHEAD: readonly string[] = ["Europe/Dublin", "Eire", "Africa/Casablanca", "Africa/El_Aaiun"];

/**
 * The instant a session starts at, in UTC: its day and time on the clock of the athlete. As .NET does, a time that the
 * clocks skip or give twice is read with the standard offset of the zone, the smaller of the two but for a few zones.
 */
export function workoutMatchingStart(
  session: Pick<MatchedSession, "performedOn" | "performedAt">,
  zone: string,
): string {
  const clock = Date.parse(`${session.performedOn}T${session.performedAt}Z`);
  const [before = 0, after = 0] = [clock - DAY, clock + DAY].map((instant) => offsetAt(instant, zone));
  const [standard, other] = before < after === STANDARD_IS_AHEAD.includes(zone) ? [after, before] : [before, after];
  const right = (offset: number) => offsetAt(clock - offset, zone) === offset;
  return new Date(clock - (right(other) && !right(standard) ? other : standard)).toISOString();
}

/** How far the clock of a zone is ahead of UTC at an instant, in milliseconds. */
function offsetAt(instant: number, zone: string): number {
  const second = Math.floor(instant / SECOND) * SECOND;
  const { day, time } = localTime(new Date(second), zone);
  return Date.parse(`${day}T${time}Z`) - second;
}
