import type { Day } from "./days";
import { Decimal } from "./decimal";
import { trim } from "./strings";

// BodyWeight.cs: a weight of the athlete on a day, typed or received from a Withings scale. One typed weight a day;
// received weigh-ins are kept beside it.

export const BODY_WEIGHT_WITHINGS = "withings";

export interface BodyWeight {
  readonly id: string;
  /** Null only for a received weigh-in that the athlete deleted: it stays so that it does not come back. */
  readonly weightKg: Decimal | null;
  /** Null for a typed weight, "withings" for a received one. */
  readonly source: string | null;
  /** The instant of a received weigh-in, in UTC, which recognises it at the next read. */
  readonly sourceAt: string | null;
  /** The estimates of the scale, never typed. */
  readonly fatMassKg: Decimal | null;
  readonly muscleMassKg: Decimal | null;
  readonly measuredOn: Day;
  /** The time on the clock; null for a weight typed for a past day. */
  readonly measuredAt: string | null;
  readonly createdAt: string;
  readonly updatedAt: string;
}

/** A weigh-in of a scale, in kg to 2 decimals. */
export interface ReceivedWeighIn {
  /** With the offset of the scale, "2026-12-04T00:42:10+01:00", which gives the time on its clock. */
  readonly at: string;
  readonly weightKg: Decimal;
  readonly fatMassKg: Decimal | null;
  readonly muscleMassKg: Decimal | null;
}

/** One value of a weigh-in, in kg, at an instant with the offset of the scale. */
export interface ReceivedValue {
  readonly at: string;
  readonly type: string;
  readonly value: number;
}

export const RECEIVED_VALUE_WEIGHT = "weight";

export const RECEIVED_VALUE_FAT_MASS = "body_fat_mass";

export const RECEIVED_VALUE_MUSCLE_MASS = "skeletal_muscle_mass";

export const bodyWeightReceived = (weight: BodyWeight) => weight.source !== null;

/** A received weigh-in that the athlete deleted: shown nowhere. */
export const bodyWeightDeleted = (weight: BodyWeight) => weight.weightKg === null;

/** The share of fat, to the whole number. */
export const bodyWeightFatPercent = ({ fatMassKg, weightKg }: BodyWeight): number | null =>
  fatMassKg && weightKg ? fatMassKg.dividedBy(weightKg).times(100).round(0, "awayFromZero").toInteger() : null;

/** Now for the athlete, whose clock `localTime` gives. */
export interface LocalNow {
  readonly instant: Date;
  readonly day: Day;
  /** "18:30:15". */
  readonly time: string;
}

/** A weight typed, checked by `bodyWeightInputValidate`. */
export const bodyWeightTyped = (input: BodyWeightInputValid, now: LocalNow, newId: () => string): BodyWeight => ({
  id: newId(),
  weightKg: input.weightKg,
  source: null,
  sourceAt: null,
  fatMassKg: null,
  muscleMassKg: null,
  measuredOn: input.measuredOn,
  measuredAt: timeOf(input, now),
  createdAt: now.instant.toISOString(),
  updatedAt: now.instant.toISOString(),
});

/** A weight or its day corrected. A weight that stays on its day keeps its time. */
export const bodyWeightCorrect = (weight: BodyWeight, input: BodyWeightInputValid, now: LocalNow): BodyWeight => ({
  ...weight,
  weightKg: input.weightKg,
  measuredOn: input.measuredOn,
  measuredAt: input.measuredOn === weight.measuredOn ? weight.measuredAt : timeOf(input, now),
  updatedAt: now.instant.toISOString(),
});

/** To the minute, for a weight of today only. */
const timeOf = (input: BodyWeightInputValid, now: LocalNow) =>
  input.measuredOn === now.day ? `${now.time.slice(0, 5)}:00` : null;

export const bodyWeightReceive = (weighIn: ReceivedWeighIn, now: Date, newId: () => string): BodyWeight => ({
  id: newId(),
  source: BODY_WEIGHT_WITHINGS,
  sourceAt: new Date(weighIn.at).toISOString(),
  createdAt: now.toISOString(),
  ...taken(weighIn, now),
});

/** The weigh-in with the values received again; null when nothing changed, or when the athlete deleted it. */
export function bodyWeightUpdate(weight: BodyWeight, weighIn: ReceivedWeighIn, now: Date): BodyWeight | null {
  const received = taken(weighIn, now);
  const same =
    sameKg(weight.weightKg, received.weightKg) &&
    sameKg(weight.fatMassKg, received.fatMassKg) &&
    sameKg(weight.muscleMassKg, received.muscleMassKg) &&
    weight.measuredOn === received.measuredOn &&
    weight.measuredAt === received.measuredAt;
  return bodyWeightDeleted(weight) || same ? null : { ...weight, ...received };
}

const sameKg = (a: Decimal | null, b: Decimal | null) => (a && b ? a.equals(b) : a === b);

const taken = ({ at, weightKg, fatMassKg, muscleMassKg }: ReceivedWeighIn, now: Date) => ({
  weightKg,
  fatMassKg,
  muscleMassKg,
  // On the clock of the scale: as written, not in UTC.
  measuredOn: at.slice(0, 10),
  measuredAt: at.slice(11, 19),
  updatedAt: now.toISOString(),
});

/** A received weigh-in deleted: it loses its values and keeps its instant, so that the next read skips it. */
export const bodyWeightForget = (weight: BodyWeight, now: Date): BodyWeight => ({
  ...weight,
  weightKg: null,
  fatMassKg: null,
  muscleMassKg: null,
  updatedAt: now.toISOString(),
});

/** The weigh-ins in the values of one read: one per instant. Those without a weight are left out; those out of bounds
 * are too, and counted. */
export function receivedWeighInGroup(values: readonly ReceivedValue[]): {
  readonly weighIns: readonly ReceivedWeighIn[];
  readonly outOfRange: number;
} {
  const instants = new Map<number, ReceivedValue[]>();
  for (const value of values) {
    const instant = Date.parse(value.at);
    instants.set(instant, [...(instants.get(instant) ?? []), value]);
  }
  const weighIns: ReceivedWeighIn[] = [];
  let outOfRange = 0;
  for (const group of instants.values()) {
    const kg = (type: string) => toKg(group.findLast((v) => v.type === type)?.value);
    const weightKg = kg(RECEIVED_VALUE_WEIGHT);
    const at = group[0]?.at;
    if (weightKg === null || at === undefined) continue;
    const fatMassKg = kg(RECEIVED_VALUE_FAT_MASS);
    const muscleMassKg = kg(RECEIVED_VALUE_MUSCLE_MASS);
    if (outside(weightKg, BODY_WEIGHT_INPUT_MIN_KG) || outside(fatMassKg, 0) || outside(muscleMassKg, 0)) outOfRange++;
    else weighIns.push({ at, weightKg, fatMassKg, muscleMassKg });
  }
  return { weighIns, outOfRange };
}

const outside = (kg: Decimal | null, min: number) =>
  kg !== null && (kg.lessThan(min) || kg.greaterThan(BODY_WEIGHT_INPUT_MAX_KG));

const toKg = (value: number | undefined) =>
  value !== undefined && Number.isFinite(value) && Math.abs(value) < 1_000_000
    ? Decimal.fromDouble(value).round(2, "awayFromZero")
    : null;

/** What can be wrong with the weight form: the screen picks the text. */
export type BodyWeightError = "weightInvalid" | "dateRequired" | "dateInFuture";

/** The weights accepted, to catch a typing error. */
export const BODY_WEIGHT_INPUT_MIN_KG = 20;

export const BODY_WEIGHT_INPUT_MAX_KG = 300;

export interface BodyWeightInputValid {
  readonly weightKg: Decimal;
  readonly measuredOn: Day;
}

/** A weight in kg, comma or point, with one decimal at most; null when it is not one, or out of bounds. */
export function bodyWeightInputRead(text: string | null): Decimal | null {
  const typed = trim(text ?? "");
  if (!/^[0-9]{2,3}([.,][0-9])?$/.test(typed)) return null;
  const kg = Decimal.of(typed.replace(",", "."));
  return outside(kg, BODY_WEIGHT_INPUT_MIN_KG) ? null : kg;
}

/** The weight typed, or null and what is wrong with it. */
export function bodyWeightInputValidate(
  weight: string | null,
  measuredOn: Day | null,
  today: Day,
): { readonly value: BodyWeightInputValid | null; readonly errors: readonly BodyWeightError[] } {
  const weightKg = bodyWeightInputRead(weight);
  const errors: BodyWeightError[] = [];
  if (weightKg === null) errors.push("weightInvalid");
  if (measuredOn === null) errors.push("dateRequired");
  else if (measuredOn > today) errors.push("dateInFuture");
  const valid = weightKg !== null && measuredOn !== null && errors.length === 0;
  return { value: valid ? { weightKg, measuredOn } : null, errors };
}
