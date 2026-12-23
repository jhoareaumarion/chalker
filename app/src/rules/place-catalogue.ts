import type { Decimal } from "./decimal";
import type { SeedMovement } from "./movement-catalogue";

// PlaceCatalogue.cs: the data. Reading and checking the seed, and the search of an area, come with #1074.

/** A part of a place with its own equipment and limits. */
export interface TrainingArea {
  readonly key: string;
  readonly name: string;
  readonly implements: readonly string[];
  readonly maxBarbellKg: Decimal | null;
  /** Nothing is dropped here. */
  readonly noDrop: boolean;
}

export interface TrainingPlace {
  readonly key: string;
  readonly name: string;
  readonly areas: readonly TrainingArea[];
}

export interface PlaceCatalogue {
  readonly all: readonly TrainingPlace[];
}

/** Whether a movement can be done here with this barbell load. Without a load it passes the maximum. */
export function trainingAreaAllows(area: TrainingArea, movement: SeedMovement, barbellKg: Decimal | null = null) {
  const needed = movement.implements ?? [];
  const usesBar = movement.isLift || needed.includes("barbell");
  const tooHeavy = barbellKg !== null && area.maxBarbellKg !== null && barbellKg.greaterThan(area.maxBarbellKg);
  return (
    needed.every((name) => area.implements.includes(name)) &&
    (!movement.isLift || area.implements.includes("barbell")) &&
    !(area.noDrop && movement.drop) &&
    !(usesBar && tooHeavy)
  );
}
