import { Decimal } from "./decimal";
import type { QuantityUnit } from "./quantity";

// Standards.cs: the box heights and the bell weights of the box.

export type StandardKind = "box" | "dumbbell" | "kettlebell";

export const STANDARDS_BOX_CM: readonly Decimal[] = ["50", "60", "75"].map(Decimal.of);

export const STANDARDS_DUMBBELL_KG: readonly Decimal[] = ["10", "12.5", "15", "17.5", "20", "22.5"].map(Decimal.of);

export const STANDARDS_KETTLEBELL_KG: readonly Decimal[] = ["4", "8", "12", "16", "20", "24", "32"].map(Decimal.of);

export const STANDARDS_DEFAULT_BOX_CM = Decimal.of(60);

export const STANDARDS_DEFAULT_DUMBBELL_KG = Decimal.of("12.5");

export const STANDARDS_DEFAULT_KETTLEBELL_KG = Decimal.of(12);

const VALUES = {
  box: STANDARDS_BOX_CM,
  dumbbell: STANDARDS_DUMBBELL_KG,
  kettlebell: STANDARDS_KETTLEBELL_KG,
};

export const standardsValues = (kind: StandardKind) => VALUES[kind];

/** The list a quantity takes, from the implements of its movement and its unit; null when the value is typed. */
export function standardsFor(implementNames: readonly string[] | null, unit: QuantityUnit | null): StandardKind | null {
  if (unit === "cm" && implementNames?.includes("box")) return "box";
  if (unit === "kg" && implementNames?.includes("dumbbell")) return "dumbbell";
  if (unit === "kg" && implementNames?.includes("kettlebell")) return "kettlebell";
  return null;
}
