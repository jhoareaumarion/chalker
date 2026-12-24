import type { QuantityUnit } from "./quantity";
import type { LiftMaxView } from "./session-maxes";
import { setEffortViewRounded } from "./set-effort-view";
import { standardsFor } from "./standards";

// Pages/Sessions/StepsFormModel.cs: how the steps count and load a movement, and the 1RM of a lift as they read it.

/** What the steps read of a movement of the catalogue: the properties of these names of `MovementChoice`. */
export interface StepsMovement {
  readonly id: string;
  readonly name: string;
  readonly defaultUnit: QuantityUnit | null;
  readonly implements: readonly string[] | null;
  readonly isRest: boolean;
}

/** What a movement is counted in at first. */
export function stepsFormModelCountOf({ defaultUnit }: StepsMovement): "cal" | "m" | "s" | "reps" {
  switch (defaultUnit) {
    case "cal":
    case "m":
      return defaultUnit;
    case "second":
    case "minute":
      return "s";
    default:
      return "reps";
  }
}

export type StepsLoad = "box" | "dumbbell" | "kettlebell" | "ball" | "barbell";

/** The load or the height the movement takes, which says how it is chosen; null for none. */
export function stepsFormModelLoadOf({ implements: names, defaultUnit }: StepsMovement): StepsLoad | null {
  const standard = standardsFor(names, defaultUnit);
  if (standard !== null) return standard;
  if (defaultUnit !== "kg") return null;
  return names?.includes("wall-ball-target") ? "ball" : "barbell";
}

/** The 1RM of a lift in kg to 0.5 kg, "102.5", as a `StepsLift` holds it; blank without one. */
export const stepsFormModelMaxOf = (view: LiftMaxView | undefined): string =>
  view ? setEffortViewRounded(view.max.loadKg).toString() : "";

/** The 1RM of the lift is an estimate, from a 3 or 5 rep max or another lift (ADR 0020), marked « ≈ ». */
export const stepsFormModelIsEstimated = (view: LiftMaxView | undefined): boolean =>
  view !== undefined && (view.max.source !== "recorded" || view.max.converted);
