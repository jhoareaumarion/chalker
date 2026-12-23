import {
  type BodyWeight,
  type BodyWeightInputValid,
  bodyWeightCorrect,
  bodyWeightForget,
  bodyWeightReceived,
  bodyWeightTyped,
  type LocalNow,
} from "./body-weight";
import type { Decimal } from "./decimal";
import { compareText } from "./strings";

// Weights.cshtml.cs, WeightFormModel.cs and the pages beside them: the list of the weights, and one typed weight a day.

/** Newest first; a weight without a time counts as the earliest of its day. Not those deleted. */
export const weightsNewestFirst = (weights: readonly BodyWeight[]): readonly BodyWeight[] =>
  weights
    .filter((w) => w.weightKg !== null)
    .sort(
      (a, b) =>
        compareText(b.measuredOn, a.measuredOn) ||
        Number(b.measuredAt !== null) - Number(a.measuredAt !== null) ||
        compareText(b.measuredAt ?? "", a.measuredAt ?? "") ||
        compareText(b.id, a.id),
    );

/** The weights typed, the only ones that the forms change. */
export const weightsTyped = (weights: readonly BodyWeight[]): readonly BodyWeight[] =>
  weights.filter((w) => !bodyWeightReceived(w));

/** The weight that the form proposes: the last typed one. A received one has more decimals than a typed one takes. */
export const weightFormLast = (weights: readonly BodyWeight[]): Decimal | null =>
  weightsNewestFirst(weightsTyped(weights))[0]?.weightKg ?? null;

/** Where the wheel starts, and the values in one tap, when no weight was typed yet. */
export const WEIGHT_FORM_START_KG = 70;

export const WEIGHT_FORM_FIRST_KG = [50, 60, 70, 80, 90, 100, 110, 120] as const;

/** What saving a typed weight changes. */
export interface WeightSaved {
  /** To write: new, or the one of its id changed. */
  readonly saved: BodyWeight;
  /** The id of a corrected weight that leaves its day for one that had a weight: to delete. */
  readonly removed: string | null;
  /** The weight that the day had, when it was another one: the list says it. */
  readonly replacedKg: Decimal | null;
}

/** Saves what was typed in the weight `corrected`, or in a new one. The weight typed for that day already gives way. */
export function weightFormSave(
  weights: readonly BodyWeight[],
  corrected: BodyWeight | null,
  input: BodyWeightInputValid,
  now: LocalNow,
  newId: () => string,
): WeightSaved {
  const sameDay = weightsTyped(weights).find((w) => w.measuredOn === input.measuredOn);
  if (sameDay && sameDay.id !== corrected?.id) {
    const replaced = sameDay.weightKg?.equals(input.weightKg) ? null : sameDay.weightKg;
    return {
      saved: bodyWeightCorrect(sameDay, input, now),
      removed: corrected?.id ?? null,
      replacedKg: replaced,
    };
  }
  const saved = corrected ? bodyWeightCorrect(corrected, input, now) : bodyWeightTyped(input, now, newId);
  return { saved, removed: null, replacedKg: null };
}

/** What deleting a weight leaves: a received one without its values, so that it does not come back; null for a typed one. */
export const weightDelete = (weight: BodyWeight, now: Date): BodyWeight | null =>
  bodyWeightReceived(weight) ? bodyWeightForget(weight, now) : null;
