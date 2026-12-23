import type { BodyWeight } from "./body-weight";
import { addDays, type Day } from "./days";
import { Decimal } from "./decimal";
import type { RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";

// WeightOfDay.cs: the weight of the athlete on a day, beside the records: the mean of the weigh-ins of the 7 days ending
// on it. Each day is averaged first, so that a day weighed three times counts once. Never stored.

/** The days of the window, the day itself included. */
export const WEIGHT_OF_DAY_DAYS = 7;

export interface DayWeight {
  readonly day: Day;
  readonly kg: Decimal;
}

/** The mean of each day that has a weigh-in, oldest first. */
export type WeightOfDay = readonly DayWeight[];

/** A deleted weigh-in does not count. */
export function weightOfDayOf(weights: readonly BodyWeight[]): WeightOfDay {
  const days = new Map<Day, Decimal[]>();
  for (const { weightKg, measuredOn } of weights) {
    if (weightKg) days.set(measuredOn, [...(days.get(measuredOn) ?? []), weightKg]);
  }
  return [...days].map(([day, kilos]) => ({ day, kg: average(kilos) })).sort((a, b) => compareText(a.day, b.day));
}

/** No weigh-in at all: no day has a weight. */
export const weightOfDayIsEmpty = (weights: WeightOfDay) => weights.length === 0;

/** The first day with a weigh-in; null without any. */
export const weightOfDayFirst = (weights: WeightOfDay): Day | null => weights[0]?.day ?? null;

/** The weight of a day; null when no weigh-in falls in its window. */
export function weightOfDayOn(weights: WeightOfDay, day: Day): Decimal | null {
  const from = addDays(day, -(WEIGHT_OF_DAY_DAYS - 1));
  const window = weights.filter((w) => w.day >= from && w.day <= day);
  return window.length === 0 ? null : average(window.map((w) => w.kg));
}

/** The weight of every day from one to another that has one, in order. */
export function weightOfDayCurve(weights: WeightOfDay, from: Day, to: Day): readonly DayWeight[] {
  const curve: DayWeight[] = [];
  for (let day = from; day <= to; day = addDays(day, 1)) {
    const kg = weightOfDayOn(weights, day);
    if (kg) curve.push({ day, kg });
  }
  return curve;
}

/** The load as a multiple of the weight, to two decimals. */
export const weightOfDayRatio = (loadKg: Decimal, weightKg: Decimal): Decimal =>
  loadKg.dividedBy(weightKg).round(2, "awayFromZero");

/** Null when the day of the record has no weight. */
export function weightOfDayRatioOf(weights: WeightOfDay, record: RepMaxRecord): Decimal | null {
  const weight = weightOfDayOn(weights, record.performedOn);
  return weight && weightOfDayRatio(record.loadKg, weight);
}

const average = (kilos: readonly Decimal[]) =>
  kilos.reduce((sum, kg) => sum.plus(kg), Decimal.of(0)).dividedBy(kilos.length);
