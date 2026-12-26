import type { Day } from "./days";
import { Decimal } from "./decimal";
import { frenchNumber } from "./french";
import { localTime } from "./local-time";
import { roundAwayFromZero } from "./round";
import type { Workout } from "./workout";

// WorkoutView.cs: a workout as the screens show it, without its texts: the sport in French and the name of the watch.

export interface WorkoutView {
  /** The start and the end on the clock of the athlete, "18:05". */
  readonly day: Day;
  readonly start: string;
  readonly end: string;
  readonly minutes: number;
  /** In kilometres, "5,8"; null without a distance. */
  readonly distance: string | null;
}

export function workoutViewOf(
  workout: Pick<Workout, "startsAt" | "endsAt" | "durationSeconds" | "distanceMeters">,
  zone: string,
): WorkoutView {
  const start = localTime(new Date(workout.startsAt), zone);
  const end = localTime(new Date(workout.endsAt), zone);
  const meters = workout.distanceMeters ?? 0;
  return {
    day: start.day,
    start: start.time.slice(0, 5),
    end: end.time.slice(0, 5),
    minutes: roundAwayFromZero(workout.durationSeconds / 60),
    distance: meters > 0 ? kilometres(meters) : null,
  };
}

/** "5,8" for 5830 m. */
export const kilometres = (meters: number): string => frenchNumber(Decimal.of(meters).dividedBy(1000), "0.0");
