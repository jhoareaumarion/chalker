import { cardioDoseZoneMinutes } from "./cardio-dose";
import { Decimal } from "./decimal";
import { frenchNumber } from "./french";
import { roundAwayFromZero } from "./round";
import {
  type HeartRateSource,
  WORKOUT_WRIST,
  type Workout,
  workoutCardioDose,
  workoutPace,
  workoutShowsMaximum,
  workoutSourceFor,
} from "./workout";
import type { PaceUnit, WorkoutPace } from "./workout-pace";
import { kilometres } from "./workout-view";

// WatchBlock.cs: what the page of a session shows of its workout, each part only when the watch gave it.

/**
 * PolarSensors.cs: whether a Polar workout without RR intervals counts as measured at the wrist. Off until #861 confirms
 * it: its source is unknown, unless the athlete chose one.
 */
export const POLAR_SENSORS_NO_RR_MEANS_WRIST = false;

/** One zone of the histogram: its limits in bpm, its minutes, and the length of its bar against the longest. */
export interface ZoneRow {
  readonly number: number;
  readonly lower: number;
  readonly upper: number;
  readonly minutes: number;
  readonly percent: number;
}

export interface WatchBlock {
  readonly source: HeartRateSource | null;
  readonly dose: number | null;
  /** For a cardio sport only: "5,8" km, or "2 000" m for the sports whose pace is by 100 or 500 m. */
  readonly distance: { readonly value: string; readonly unit: "km" | "m" } | null;
  /** "5:23", or "28,4" for kilometres per hour. */
  readonly pace: { readonly value: string; readonly unit: PaceUnit } | null;
  readonly averageHeartRate: number | null;
  /** Null at the wrist too, where it is not shown nor marked on the chart. */
  readonly maximumHeartRate: number | null;
  /** Zone 5 first; empty without the zones. */
  readonly zones: readonly ZoneRow[];
  /** The page says that the wrist is less exact. */
  readonly wrist: boolean;
}

/** `sensor` is the choice of the athlete for this watch, null to infer. */
export function watchBlockOf(workout: Workout, sensor: string | null): WatchBlock {
  const source = workoutSourceFor(workout, sensor, POLAR_SENSORS_NO_RR_MEANS_WRIST);
  const pace = workoutPace(workout);
  return {
    source,
    dose: workoutCardioDose(workout),
    distance: pace && workout.distanceMeters !== null ? distance(workout.distanceMeters, pace.unit) : null,
    pace: pace && { value: watchBlockPaceText(pace), unit: pace.unit },
    averageHeartRate: workout.averageHeartRate,
    maximumHeartRate: workoutShowsMaximum(source) ? workout.maximumHeartRate : null,
    zones: zoneRows(workout),
    wrist: source === WORKOUT_WRIST,
  };
}

const distance = (meters: number, unit: PaceUnit) =>
  unit === "per500Metres" || unit === "per100Metres"
    ? ({ value: frenchNumber(Decimal.of(meters), "N0"), unit: "m" } as const)
    : ({ value: kilometres(meters), unit: "km" } as const);

export function watchBlockPaceText({ unit, value }: WorkoutPace): string {
  // C# writes a double from its 15 first digits.
  if (unit === "kilometresPerHour") return frenchNumber(Decimal.of(value.toPrecision(15)), "0.0");
  const seconds = roundAwayFromZero(value);
  return `${Math.trunc(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
}

function zoneRows(workout: Workout): readonly ZoneRow[] {
  const minutes = cardioDoseZoneMinutes(workout.zoneSeconds);
  const { zoneLowerLimits: lowers, zoneUpperLimits: uppers } = workout;
  if (!minutes || !lowers || !uppers) return [];
  const longest = Math.max(1, ...minutes);
  return minutes
    .map((spent, i) => ({
      number: i + 1,
      lower: lowers[i] ?? 0,
      upper: uppers[i] ?? 0,
      minutes: spent,
      percent: roundAwayFromZero((100 * spent) / longest),
    }))
    .reverse();
}

/** The time per zone on the card of a session: zone 1 first, those that round to 0 left out. */
export interface ZoneStack {
  readonly zones: readonly { readonly number: number; readonly minutes: number }[];
  readonly total: number;
}

/** Null without the zones, or when they all round to 0. */
export function zoneStackOf(workout: Workout): ZoneStack | null {
  const zones = (cardioDoseZoneMinutes(workout.zoneSeconds) ?? [])
    .map((minutes, i) => ({ number: i + 1, minutes }))
    .filter((zone) => zone.minutes > 0);
  return zones.length === 0 ? null : { zones, total: zones.reduce((sum, zone) => sum + zone.minutes, 0) };
}
