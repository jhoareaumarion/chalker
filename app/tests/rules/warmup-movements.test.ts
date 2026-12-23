import type { TrainingArea } from "../../src/rules/place-catalogue";
import {
  WARMUP_MOVEMENTS_GENERAL,
  WARMUP_MOVEMENTS_TARGETED,
  warmupMovementsFor,
} from "../../src/rules/warmup-movements";
import { compare } from "../comparison/compare";
import { movementCatalogue } from "../comparison/made-up";

compare("warmup-movements", ({ muscles, area }: { muscles?: string[]; area?: TrainingArea | null }) =>
  muscles
    ? warmupMovementsFor(muscles, movementCatalogue, area)
    : { general: WARMUP_MOVEMENTS_GENERAL, targeted: WARMUP_MOVEMENTS_TARGETED },
);
