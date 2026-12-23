import { partMovementCount, partMovementCountedUnit, type UnitValue } from "../../src/rules/session";
import { compare } from "../comparison/compare";

compare("set-counts", ({ reps, quantities }: { reps: number | null; quantities: UnitValue[] }) => ({
  count: partMovementCount(reps, quantities),
  unit: partMovementCountedUnit(quantities),
}));
