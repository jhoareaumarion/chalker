import type { Decimal } from "../../src/rules/decimal";
import { type EffortOf, setEffortViewOf, setEffortViewRounded } from "../../src/rules/set-effort-view";
import { compare } from "../comparison/compare";

type Input = { basis: EffortOf; maxKg: Decimal; reps: number; loads: Decimal[] } | { loads: Decimal[] };

compare("set-effort-views", (input: Input) =>
  "basis" in input
    ? input.loads.map((load) => setEffortViewOf(input.reps, load, input.maxKg, input.basis))
    : input.loads.map(setEffortViewRounded),
);
