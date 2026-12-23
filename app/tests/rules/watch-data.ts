import { addDays, type Day } from "../../src/rules/days";
import { type Night, nightDraw } from "../../src/rules/night";
import type { LoadedSession } from "../../src/rules/trend-queries";
import { type Workout, workoutReceive } from "../../src/rules/workout";
import { newId } from "../comparison/made-up";

// Made-up workouts, nights and sessions, for the tests of what the C# reads in a database and this port in lists.

/** A Tuesday. */
export const TODAY: Day = "2026-12-22";

export const ago = (days: number): Day => addDays(TODAY, -days);

export const night = (daysAgo: number, more: Partial<Night> = {}): Night => ({
  ...nightDraw(
    "polar",
    ago(daysAgo),
    ["s"],
    `${ago(daysAgo + 1)}T22:30:00Z`,
    `${ago(daysAgo)}T06:15:00Z`,
    27000,
    50 + (daysAgo % 7),
    52,
    newId,
  ),
  ...more,
});

export const nights = (from: number, count: number, more: Partial<Night> = {}): Night[] =>
  Array.from({ length: count }, (_, i) => night(from + i, more));

/** An hour of strength, unless a test says otherwise. */
export const workout = (startsAt: string, more: Partial<Workout> = {}): Workout => {
  const made = workoutReceive("polar", "s", "strength_training", startsAt, 3600, null, null, null, newId);
  return { ...made, ...more };
};

export const loaded = (daysAgo: number, more: Partial<LoadedSession> = {}): LoadedSession => ({
  id: newId(),
  performedOn: ago(daysAgo),
  isPlanned: false,
  rpe: 5,
  durationSeconds: 3600,
  durationSource: "typed",
  ...more,
});
