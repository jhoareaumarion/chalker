import { roundAwayFromZero } from "./round";
import type { DurationSource } from "./session";

// SessionLoad.cs: the load of a session, the rating given times the duration in minutes. Never stored.

/** Where the duration that counts comes from: typed by the athlete, the linked workout, or the run. */
export type DurationOrigin = "typed" | "watch" | "run";

/** The duration that counts in the load of a session. */
export interface CountedDuration {
  readonly seconds: number;
  readonly origin: DurationOrigin;
}

/** The whole minutes of a duration, the figure shown and the one multiplied; null for none, or under half a minute. */
export function sessionLoadMinutes(durationSeconds: number | null): number | null {
  if (durationSeconds === null || durationSeconds <= 0) return null;
  const minutes = roundAwayFromZero(durationSeconds / 60);
  return minutes > 0 ? minutes : null;
}

/** The load; null without a rating or without a duration. */
export function sessionLoadOf(rating: number | null, durationSeconds: number | null): number | null {
  const minutes = sessionLoadMinutes(durationSeconds);
  return rating === null || minutes === null ? null : rating * minutes;
}

/**
 * The duration that counts for a done session: a typed one, then the one of the linked workout, then the one of the run.
 * `watchSeconds` is null when no workout is linked.
 */
export function sessionLoadCounted(
  sessionSeconds: number | null,
  source: DurationSource | null,
  watchSeconds: number | null,
): CountedDuration | null {
  const own = sessionSeconds !== null && sessionSeconds > 0 ? sessionSeconds : null;
  if (source === "typed" && own !== null) return { seconds: own, origin: "typed" };
  if (watchSeconds !== null && watchSeconds > 0) return { seconds: watchSeconds, origin: "watch" };
  return own === null ? null : { seconds: own, origin: "run" };
}
