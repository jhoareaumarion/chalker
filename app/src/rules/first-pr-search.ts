import { Decimal } from "./decimal";
import { KILOGRAMS_MAX } from "./kilograms";
import type { SeedMovement } from "./movement-catalogue";

// FirstPrSearch.cs: the search of a first PR of a strength lift (ADR 0045), in sets of 3 from the empty bar, each next
// load chosen from the reps the athlete says they had left.

/** The reps of a set of the search. */
export const FIRST_PR_SEARCH_REPS = 3;

/** The most reps in reserve that can be said: 5 means 5 or more. */
export const FIRST_PR_SEARCH_MAX_RESERVE = 5;

/** The search stops once this many reps or fewer were left: the set was the max. */
export const FIRST_PR_SEARCH_STOP_AT = 1;

/** Squats, deadlifts and the hip thrust step up faster than the presses. */
export const firstPrSearchLowerBody = (seed: SeedMovement) =>
  seed.pattern === "squat" || seed.pattern === "hinge" || seed.family === "squat" || seed.family === "deadlift";

/** Whether the search is over after a set with this many reps left. */
export const firstPrSearchStops = (reserve: number) => reserve <= FIRST_PR_SEARCH_STOP_AT;

/** The kg to add after a set; 0 when the search stops. */
export function firstPrSearchAdd(lowerBody: boolean, reserve: number): Decimal {
  if (firstPrSearchStops(reserve)) return Decimal.of(0);
  if (reserve >= 5) return Decimal.of(lowerBody ? 10 : 5);
  return Decimal.of(reserve >= 3 && lowerBody ? 5 : "2.5");
}

/** The rest before the next set. */
export const firstPrSearchRestSeconds = (reserve: number) => (reserve <= 3 ? 180 : 120);

/** The next load; null when the search stops or the bar could not hold it. */
export function firstPrSearchNext(loadKg: Decimal, lowerBody: boolean, reserve: number): Decimal | null {
  const next = loadKg.plus(firstPrSearchAdd(lowerBody, reserve));
  return firstPrSearchStops(reserve) || next.greaterThan(KILOGRAMS_MAX) ? null : next;
}
