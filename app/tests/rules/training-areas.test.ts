import type { Decimal } from "../../src/rules/decimal";
import { type TrainingArea, trainingAreaAllows } from "../../src/rules/place-catalogue";
import { compare } from "../comparison/compare";
import { movementCatalogue } from "../comparison/made-up";

compare("training-areas", ({ area, loads }: { area: TrainingArea; loads: (Decimal | null)[] }) =>
  movementCatalogue.all.map((movement) => ({
    name: movement.name,
    allowed: loads.map((load) => trainingAreaAllows(area, movement, load)),
  })),
);
