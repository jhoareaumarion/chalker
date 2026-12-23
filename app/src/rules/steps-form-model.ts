import type { QuantityUnit } from "./quantity";
import { standardsFor } from "./standards";

// Pages/Sessions/StepsFormModel.cs, `CountOf` and `LoadOf`: how the steps count and load a movement.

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
