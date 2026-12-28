import { Decimal } from "./decimal";
import { KILOGRAMS_MAX } from "./kilograms";
import { PRESCRIPTION_BASE, PRESCRIPTION_STRENGTH, type Prescription, prescriptionEquals } from "./renfo-planner";
import { type StandardKind, standardsValues } from "./standards";

// The steps of load of a proposed Renfo, in the app (ADR 0075, section 3). The site keeps steps of 5 kg on a barbell:
// `asSite`, for the comparison with the C# only.

const LIGHT_STEP_KG = Decimal.of("2.5");

const HEAVY_STEP_KG = Decimal.of(5);

/** From this load, a barbell steps by 5 kg. */
const HEAVY_BAR_KG = Decimal.of(75);

const EMPTY_BAR_KG = Decimal.of(20);

/** Over this rise, the next load is too far for the usual top of the target. */
const FAR_RISE = Decimal.of("0.1");

/** The top of the target in base when the next load is far. */
const FAR_MAX_REPS = 20;

/** What a load is made of: the list of a dumbbell or a kettlebell, a barbell, or neither. */
export interface LoadKind {
  readonly bell: StandardKind | null;
  readonly barbell: boolean;
}

/** The load of a barbell to start with: to the nearest 2.5 kg under 75 kg, to the nearest 5 kg from there. */
export function loadStepsRoundBarbell(kg: Decimal, asSite = false): Decimal {
  const step = asSite || !kg.lessThan(HEAVY_BAR_KG) ? HEAVY_STEP_KG : LIGHT_STEP_KG;
  return kg.dividedBy(step).round(0, "awayFromZero").times(step);
}

/** The load one step up or down; the load itself when there is none that way. */
export function loadStepsNext(load: Decimal, way: -1 | 1, { bell, barbell }: LoadKind, asSite = false): Decimal {
  if (bell !== null) {
    const bells = standardsValues(bell).toSorted((a, b) => a.compare(b));
    return (way > 0 ? bells.find((kg) => kg.greaterThan(load)) : bells.findLast((kg) => kg.lessThan(load))) ?? load;
  }
  const isHeavy = way > 0 ? !load.lessThan(HEAVY_BAR_KG) : load.greaterThan(HEAVY_BAR_KG);
  const step = barbell && (asSite || isHeavy) ? HEAVY_STEP_KG : LIGHT_STEP_KG;
  const next = load.plus(step.times(way));
  // Never under the empty bar, unless it already was.
  const floor = !barbell ? LIGHT_STEP_KG : load.lessThan(EMPTY_BAR_KG) ? load : EMPTY_BAR_KG;
  if (next.lessThan(floor)) return floor;
  return next.greaterThan(KILOGRAMS_MAX) ? KILOGRAMS_MAX : next;
}

/** The reps every set must reach before a step up from this load: more in base when the next one is far. */
export function loadStepsMaxReps(prescription: Prescription, load: Decimal, kind: LoadKind, asSite = false): number {
  if (asSite || !prescriptionEquals(prescription, PRESCRIPTION_BASE)) return prescription.maxReps;
  const isFar = loadStepsNext(load, 1, kind).minus(load).greaterThan(load.times(FAR_RISE));
  return isFar ? FAR_MAX_REPS : prescription.maxReps;
}

/** One rep is about 2 % of the 1RM: a load done for r reps is one of 50 − r parts in 50 (Nuzzo 2024). */
const REPS_AT_NOTHING = 50;

/** The fewest and the most reps after a step up. */
const AFTER_STEP = { base: [8, 12], strength: [3, 5] } as const;

/** After a step up from a load done for these reps, the reps of the same effort, for an average person. */
export function loadStepsRepsAfter(prescription: Prescription, reps: number, load: Decimal, next: Decimal): number {
  const [least, most] = prescriptionEquals(prescription, PRESCRIPTION_STRENGTH) ? AFTER_STEP.strength : AFTER_STEP.base;
  const same = Decimal.of(REPS_AT_NOTHING).minus(next.times(REPS_AT_NOTHING - reps).dividedBy(load));
  return Math.min(most, Math.max(least, same.toInteger()));
}
