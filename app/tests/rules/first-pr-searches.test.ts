import type { Decimal } from "../../src/rules/decimal";
import {
  firstPrSearchAdd,
  firstPrSearchLowerBody,
  firstPrSearchNext,
  firstPrSearchRestSeconds,
  firstPrSearchStops,
} from "../../src/rules/first-pr-search";
import type { SeedMovement } from "../../src/rules/movement-catalogue";
import { compare } from "../comparison/compare";

compare("first-pr-searches", (input: { seeds: SeedMovement[] } | { reserve: number; loads: Decimal[] }) => {
  if ("seeds" in input) return input.seeds.map(firstPrSearchLowerBody);
  const { reserve, loads } = input;
  return {
    stops: firstPrSearchStops(reserve),
    rest: firstPrSearchRestSeconds(reserve),
    bodies: [true, false].map((lower) => ({
      add: firstPrSearchAdd(lower, reserve),
      next: loads.map((load) => firstPrSearchNext(load, lower, reserve)),
    })),
  };
});
