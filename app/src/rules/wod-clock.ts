import type { RunScore, WodPart } from "./run-model";
import { type EmomPart, emomPartInTurn, sessionPartLines } from "./session";
import { SESSION_INPUT_MAX_TIME_SECONDS } from "./session-input";

// The app alone: the site has no clock for a WOD, which is done with the one of the box (#1115, decision A). A WOD is timed
// in one go, as many times as it is done. Everything here is read from the whole seconds left, themselves worked out from
// the instant the clock ends (run-progress.ts): nothing is counted, so a phone that sleeps loses nothing.

export interface WodClock {
  /** The seconds until it stops by itself. */
  readonly seconds: number;
  /** A For Time counts up, the others down. */
  readonly counts: "up" | "down";
  /** The lengths of the intervals of an EMOM, or of the times an AMRAP is done, one after the other; null for one alone. */
  readonly intervals: readonly number[] | null;
  /** A For Time without a cap: `seconds` is the longest time a score can have, and says nothing to the athlete. */
  readonly isOpen: boolean;
}

export function wodClockOf(part: WodPart): WodClock {
  const { times } = part;
  if (part.type === "for_time") {
    const cap = part.timeCapSeconds;
    return {
      seconds: cap === null ? SESSION_INPUT_MAX_TIME_SECONDS : cap * times,
      counts: "up",
      intervals: null,
      isOpen: cap === null,
    };
  }
  const once = part.type === "emom" ? emomIntervals(part) : [part.durationSeconds];
  const intervals = Array.from({ length: times }, () => once).flat();
  return {
    seconds: intervals.reduce((sum, seconds) => sum + seconds, 0),
    counts: "down",
    intervals: part.type === "emom" || times > 1 ? intervals : null,
    isOpen: false,
  };
}

/** The length of a movement done in turn that has none, as `sessionInputScore` reads it. */
const IN_TURN_SECONDS = 60;

/** The lines of movements done in turn, each with its seconds; null when each interval has them all. */
function turnOf(part: EmomPart) {
  if (!emomPartInTurn(part)) return null;
  return sessionPartLines(part)
    .map(([line], index) => ({ index, seconds: line.intervalSeconds ?? line.restSeconds ?? IN_TURN_SECONDS }))
    .filter(({ seconds }) => seconds > 0);
}

/** The line done in an interval, from 1, by its place in `sessionPartLines`; null when each interval has them all. */
export function wodClockLine(part: EmomPart, interval: number): number | null {
  const turn = turnOf(part);
  if (!turn) return null;
  // Done several times, it starts again with its first line.
  return turn[((interval - 1) % emomIntervals(part).length) % turn.length]?.index ?? null;
}

/** Movements done in turn start again until the total is reached, which may cut the last one short. */
function emomIntervals(part: EmomPart): readonly number[] {
  const { intervalSeconds, intervalCount } = part;
  const turn = turnOf(part);
  if (!turn) return Array.from({ length: intervalCount }, () => intervalSeconds);
  const intervals: number[] = [];
  let left = intervalSeconds * intervalCount;
  while (left > 0) {
    const seconds = Math.min(left, turn[intervals.length % turn.length]?.seconds ?? left);
    intervals.push(seconds);
    left -= seconds;
  }
  return intervals;
}

export interface WodClockPlace {
  /** From 1. */
  readonly interval: number;
  /** The whole seconds of the interval, and those left in it. */
  readonly seconds: number;
  readonly left: number;
}

/** Where the clock is with so many whole seconds left. An interval starts at the second the one before it ends. */
export function wodClockAt({ seconds, intervals }: WodClock, left: number): WodClockPlace {
  let into = seconds - left;
  const all = intervals ?? [seconds];
  for (const [i, length] of all.entries()) {
    if (into < length) return { interval: i + 1, seconds: length, left: length - into };
    into -= length;
  }
  return { interval: all.length, seconds: all.at(-1) ?? 0, left: 0 };
}

/** The seconds to show: those spent for a For Time, else those left in the interval. */
export const wodClockShown = (clock: WodClock, left: number): number =>
  clock.counts === "up" ? clock.seconds - left : wodClockAt(clock, left).left;

/**
 * What the clock says of the score, once it stopped after so many seconds: the time of a For Time, or its cap. A time that
 * its score cannot hold, 0 or over the cap of one time of several, is left to the athlete.
 */
export function wodClockScore(part: WodPart, seconds: number): Partial<RunScore> {
  if (part.type !== "for_time") return {};
  const { timeCapSeconds: cap } = part;
  const isCapped = cap !== null && seconds >= cap * part.times;
  const isTime = !isCapped && seconds > 0 && seconds <= (cap ?? SESSION_INPUT_MAX_TIME_SECONDS);
  return {
    outcome: isCapped ? "capped" : "finished",
    timeMinutes: isTime ? String(Math.trunc(seconds / 60)) : "",
    timeSeconds: isTime ? String(seconds % 60) : "",
  };
}
