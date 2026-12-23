import { trim } from "./strings";

// Pages/Sessions/Duration.cshtml.cs: the duration of a session done, typed in whole minutes.

export const DURATION_LEAST = 1;

export const DURATION_MOST = 240;

/** The usual durations, in one tap. */
export const DURATION_USUAL: readonly number[] = [30, 45, 60, 75, 90];

/** The minutes the wheel opens on: those that count, within the bounds; 60 without one. */
export const durationOpensOn = (minutes: number | null) =>
  minutes === null ? 60 : Math.max(DURATION_LEAST, Math.min(minutes, DURATION_MOST));

/** The minutes typed, for `sessionTypeDuration` once in seconds; null when they are refused. */
export function durationMinutes(text: string | null): number | null {
  const typed = trim(text ?? "");
  const minutes = /^[0-9]+$/.test(typed) ? Number(typed) : 0;
  return minutes >= DURATION_LEAST && minutes <= DURATION_MOST ? minutes : null;
}
