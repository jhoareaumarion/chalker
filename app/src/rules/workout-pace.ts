// WorkoutPace.cs: the pace of a workout of a cardio sport.

/** Minutes per kilometre, per 500 m or per 100 m; or kilometres per hour. */
export type PaceUnit = "perKilometre" | "per500Metres" | "kilometresPerHour" | "per100Metres";

export interface WorkoutPace {
  readonly unit: PaceUnit;
  /** The seconds per unit of distance, or the kilometres per hour. */
  readonly value: number;
}

/** The unit of each cardio sport, by its type in the common model: the only sports with a pace. */
export const WORKOUT_PACE_UNITS: Readonly<Record<string, PaceUnit>> = {
  running: "perKilometre",
  trail_running: "perKilometre",
  treadmill: "perKilometre",
  walking: "perKilometre",
  rowing: "per500Metres",
  rowing_machine: "per500Metres",
  cycling: "kilometresPerHour",
  indoor_cycling: "kilometresPerHour",
  mountain_biking: "kilometresPerHour",
  cyclocross: "kilometresPerHour",
  swimming: "per100Metres",
  pool_swimming: "per100Metres",
  open_water_swimming: "per100Metres",
};

/** Null for a sport that is not cardio, or without a distance or a duration. */
export function workoutPaceOf(
  sport: string,
  distanceMeters: number | null,
  durationSeconds: number,
): WorkoutPace | null {
  const unit = Object.hasOwn(WORKOUT_PACE_UNITS, sport) ? WORKOUT_PACE_UNITS[sport] : undefined;
  if (unit === undefined || distanceMeters === null || distanceMeters <= 0 || durationSeconds <= 0) return null;
  return { unit, value: pace(unit, distanceMeters, durationSeconds) };
}

function pace(unit: PaceUnit, meters: number, seconds: number): number {
  switch (unit) {
    case "perKilometre":
      return (seconds / meters) * 1000;
    case "per500Metres":
      return (seconds / meters) * 500;
    case "per100Metres":
      return (seconds / meters) * 100;
    case "kilometresPerHour":
      return meters / 1000 / (seconds / 3600);
  }
}
