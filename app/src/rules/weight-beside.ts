import type { BodyWeight } from "./body-weight";
import { addDays, type Day } from "./days";
import type { Decimal } from "./decimal";
import { prRulesCurrentPr } from "./pr-rules";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";
import {
  type DayWeight,
  WEIGHT_OF_DAY_DAYS,
  type WeightOfDay,
  weightOfDayCurve,
  weightOfDayIsEmpty,
  weightOfDayOf,
  weightOfDayOn,
  weightOfDayRatioOf,
} from "./weight-of-day";

// WeightBeside.cs, Lift.cshtml.cs and Progress.cshtml.cs: the weight beside the records, when the athlete shows it.

/** Null when the athlete hid the weight, or has no weigh-in. */
export function weightBesideLoad(weights: readonly BodyWeight[], isShown: boolean): WeightOfDay | null {
  const ofDay = weightOfDayOf(weights);
  return isShown && !weightOfDayIsEmpty(ofDay) ? ofDay : null;
}

/** The record with the best ratio to the weight of its day, when it is not the PR. */
export interface BestRatio {
  readonly record: RepMaxRecord;
  readonly ratio: Decimal;
}

/**
 * The best ratio of the records of a lift and a rep count; the heaviest, then the latest, of equal ones. Null when the PR
 * has the best one already.
 */
export function liftBestRatio(records: readonly RepMaxRecord[], weights: WeightOfDay): BestRatio | null {
  const [best] = records
    .flatMap((record) => {
      const ratio = weightOfDayRatioOf(weights, record);
      return ratio ? [{ record, ratio }] : [];
    })
    .sort(
      (a, b) =>
        b.ratio.compare(a.ratio) ||
        b.record.loadKg.compare(a.record.loadKg) ||
        compareText(b.record.performedOn, a.record.performedOn),
    );
  const pr = prRulesCurrentPr(records);
  if (!best || !pr) return null;
  return best.ratio.greaterThan(weightOfDayRatioOf(weights, pr) ?? 0) ? best : null;
}

/** The weight under the records of a lift, from a week before the first record that has one; empty without any. */
export function liftWeightCurve(
  records: readonly RepMaxRecord[],
  weights: WeightOfDay,
  today: Day,
): readonly DayWeight[] {
  const first = records
    .map((r) => r.performedOn)
    .filter((day) => weightOfDayOn(weights, day) !== null)
    .sort(compareText)[0];
  return first === undefined ? [] : weightOfDayCurve(weights, addDays(first, -(WEIGHT_OF_DAY_DAYS - 1)), today);
}

/** The records of a lift that have a ratio, by rep count, over time. */
export interface ProgressCard {
  readonly movementId: string;
  readonly series: readonly { readonly reps: number; readonly lines: readonly ProgressLine[] }[];
}

export interface ProgressLine {
  readonly record: RepMaxRecord;
  readonly weightKg: Decimal;
  readonly ratio: Decimal;
}

export interface Progress {
  /** In the order in which the lifts come in the records: the screen gives them the one of the PR board. */
  readonly cards: readonly ProgressCard[];
  /** The days of those records, oldest first, with their weight. */
  readonly days: readonly DayWeight[];
  /** From the first of them to the last. */
  readonly curve: readonly DayWeight[];
}

/** « Progrès »: the lifts with two records at least that have a ratio. */
export function progressOf(records: readonly RepMaxRecord[], weights: WeightOfDay): Progress {
  const lines = records.flatMap((record): ProgressLine[] => {
    const weightKg = weightOfDayOn(weights, record.performedOn);
    const ratio = weightOfDayRatioOf(weights, record);
    return weightKg && ratio ? [{ record, weightKg, ratio }] : [];
  });
  const cards = [...new Set(lines.map((line) => line.record.movementId))]
    .map((movementId) => ({ movementId, own: lines.filter((line) => line.record.movementId === movementId) }))
    .filter(({ own }) => own.length >= 2)
    .map(({ movementId, own }) => ({
      movementId,
      series: REP_MAX_RECORD_REP_CHOICES.map((reps) => ({
        reps,
        lines: own
          .filter((line) => line.record.reps === reps)
          .sort(
            (a, b) =>
              compareText(a.record.performedOn, b.record.performedOn) || a.record.loadKg.compare(b.record.loadKg),
          ),
      })).filter((series) => series.lines.length > 0),
    }));
  const byDay = new Map(
    cards
      .flatMap((card) => card.series.flatMap((series) => series.lines))
      .map((line) => [line.record.performedOn, line.weightKg]),
  );
  const days = [...byDay].map(([day, kg]) => ({ day, kg })).sort((a, b) => compareText(a.day, b.day));
  const first = days[0]?.day;
  const last = days.at(-1)?.day;
  return {
    cards,
    days,
    curve: first === undefined || last === undefined ? [] : weightOfDayCurve(weights, first, last),
  };
}
