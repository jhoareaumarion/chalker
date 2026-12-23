import type { Decimal } from "./decimal";
import { RENFO_PLANNER_SETUP_SECONDS } from "./renfo-planner";
import type { Sex } from "./sex";
import type { Skillset } from "./skill-catalogue";
import {
  STANDARDS_BOX_CM,
  STANDARDS_DEFAULT_BOX_CM,
  STANDARDS_DEFAULT_DUMBBELL_KG,
  STANDARDS_DEFAULT_KETTLEBELL_KG,
  STANDARDS_DUMBBELL_KG,
  STANDARDS_KETTLEBELL_KG,
  type StandardKind,
} from "./standards";

// Athlete.cs: the settings of the athlete, their defaults and limits, and their order of the skillsets. A choice that
// is refused gives null, where the C# returns false and changes nothing.

/** The countdowns of a run the athlete can choose, in seconds, the usual one first. */
export const ATHLETE_COUNTDOWNS: readonly number[] = [3, 5];

/** The rests between two parts of a run the athlete can choose, in seconds. */
export const ATHLETE_PART_RESTS: readonly number[] = [60, RENFO_PLANNER_SETUP_SECONDS, 180, 300];

/** The bars the athlete can choose, in kg, the usual one first. */
export const ATHLETE_BARS: readonly number[] = [20, 15, 10];

/** The heights accepted, in whole centimetres: there to catch a typing error. */
export const ATHLETE_MIN_HEIGHT_CM = 100;

export const ATHLETE_MAX_HEIGHT_CM = 250;

/** What says how the heart rate of a watch is measured: `Workout.Chest` or `Workout.Wrist`. */
export type AthleteSensor = "chest" | "wrist";

export interface Athlete {
  /** The order of the skillsets, by key. Null: the order of the tree. */
  readonly skillsetOrder: readonly string[] | null;
  readonly defaultBoxCm: Decimal;
  readonly defaultDumbbellKg: Decimal;
  readonly defaultKettlebellKg: Decimal;
  readonly countdownSeconds: number;
  readonly partRestSeconds: number;
  /** The sessions aimed at each week; null for no target. */
  readonly weeklyTarget: number | null;
  readonly barKg: number;
  readonly sex: Sex | null;
  readonly heightCm: number | null;
  readonly showsWeightWithPrs: boolean;
  /** Null leaves it to the inference. */
  readonly polarSensor: AthleteSensor | null;
  readonly garminSensor: AthleteSensor | null;
}

/** An athlete who has chosen nothing yet. */
export const newAthlete = (): Athlete => ({
  skillsetOrder: null,
  defaultBoxCm: STANDARDS_DEFAULT_BOX_CM,
  defaultDumbbellKg: STANDARDS_DEFAULT_DUMBBELL_KG,
  defaultKettlebellKg: STANDARDS_DEFAULT_KETTLEBELL_KG,
  countdownSeconds: 3,
  partRestSeconds: RENFO_PLANNER_SETUP_SECONDS,
  weeklyTarget: null,
  barKg: 20,
  sex: null,
  heightCm: null,
  showsWeightWithPrs: true,
  polarSensor: null,
  garminSensor: null,
});

/** The skillsets in the athlete's order. One they never placed comes after, in the order of the tree. */
export function athleteInMyOrder(athlete: Athlete, skillsets: readonly Skillset[]): Skillset[] {
  const order = athlete.skillsetOrder ?? [];
  const place = ({ key }: Skillset) => {
    const at = order.indexOf(key);
    return at < 0 ? order.length : at;
  };
  return skillsets.toSorted((a, b) => place(a) - place(b));
}

/** Swaps a skillset with its neighbour, before it (-1) or after it (1). Null when there is no such one. */
export function athleteMoveSkillset(
  athlete: Athlete,
  skillsets: readonly Skillset[],
  key: string,
  step: number,
): Athlete | null {
  const keys = athleteInMyOrder(athlete, skillsets).map((s) => s.key);
  const from = keys.indexOf(key);
  const moved = keys[from];
  const neighbour = keys[from + step];
  if ((step !== -1 && step !== 1) || moved === undefined || neighbour === undefined) return null;
  keys[from] = neighbour;
  keys[from + step] = moved;
  return { ...athlete, skillsetOrder: keys };
}

/** The athlete's default for a standard list. */
export function athleteDefaultFor(athlete: Athlete, kind: StandardKind): Decimal {
  if (kind === "box") return athlete.defaultBoxCm;
  return kind === "dumbbell" ? athlete.defaultDumbbellKg : athlete.defaultKettlebellKg;
}

/** The three defaults, each a standard value. */
export function athleteChooseDefaults(
  athlete: Athlete,
  boxCm: Decimal,
  dumbbellKg: Decimal,
  kettlebellKg: Decimal,
): Athlete | null {
  const has = (values: readonly Decimal[], value: Decimal) => values.some((v) => v.equals(value));
  return has(STANDARDS_BOX_CM, boxCm) &&
    has(STANDARDS_DUMBBELL_KG, dumbbellKg) &&
    has(STANDARDS_KETTLEBELL_KG, kettlebellKg)
    ? { ...athlete, defaultBoxCm: boxCm, defaultDumbbellKg: dumbbellKg, defaultKettlebellKg: kettlebellKg }
    : null;
}

export const athleteChooseCountdown = (athlete: Athlete, seconds: number): Athlete | null =>
  ATHLETE_COUNTDOWNS.includes(seconds) ? { ...athlete, countdownSeconds: seconds } : null;

export const athleteChoosePartRest = (athlete: Athlete, seconds: number): Athlete | null =>
  ATHLETE_PART_RESTS.includes(seconds) ? { ...athlete, partRestSeconds: seconds } : null;

/**
 * Sets the weekly target, or clears it with null. `limits` are `Regularity.MinTarget` and `MaxTarget`, which the port
 * of `Regularity` gives.
 */
export const athleteChooseWeeklyTarget = (
  athlete: Athlete,
  target: number | null,
  limits: { readonly min: number; readonly max: number },
): Athlete | null =>
  target !== null && (target < limits.min || target > limits.max) ? null : { ...athlete, weeklyTarget: target };

export const athleteChooseBar = (athlete: Athlete, kg: number): Athlete | null =>
  ATHLETE_BARS.includes(kg) ? { ...athlete, barKg: kg } : null;

export const athleteChooseSex = (athlete: Athlete, sex: Sex): Athlete => ({ ...athlete, sex });

/** Sets the height, or removes it with null. */
export const athleteChooseHeight = (athlete: Athlete, cm: number | null): Athlete | null =>
  cm !== null && (cm < ATHLETE_MIN_HEIGHT_CM || cm > ATHLETE_MAX_HEIGHT_CM) ? null : { ...athlete, heightCm: cm };

export const athleteShowWeightWithPrs = (athlete: Athlete, shown: boolean): Athlete => ({
  ...athlete,
  showsWeightWithPrs: shown,
});

const isSensor = (sensor: string | null): sensor is AthleteSensor | null =>
  sensor === null || sensor === "chest" || sensor === "wrist";

export const athleteChoosePolarSensor = (athlete: Athlete, sensor: string | null): Athlete | null =>
  isSensor(sensor) ? { ...athlete, polarSensor: sensor } : null;

export const athleteChooseGarminSensor = (athlete: Athlete, sensor: string | null): Athlete | null =>
  isSensor(sensor) ? { ...athlete, garminSensor: sensor } : null;
