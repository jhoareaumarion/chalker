import { roundAwayFromZero, roundToEven } from "../../src/rules/round";
import { compare } from "../comparison/compare";

// + 0: -0 and 0 are the same number.
compare("doubles", ({ value }: { value: number }) => ({
  awayFromZero: roundAwayFromZero(value) + 0,
  toEven: roundToEven(value) + 0,
}));
