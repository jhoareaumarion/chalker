import {
  BARBELL_PLATES_SIZES,
  barbellPlatesFewest,
  barbellPlatesMakes,
  barbellPlatesSide,
  barbellPlatesUsed,
} from "../../src/rules/barbell-plates";
import type { Decimal } from "../../src/rules/decimal";
import { compare } from "../comparison/compare";

interface Input {
  loads: Decimal[];
  bar: Decimal;
  /** The plates taken out; null for the fewest. */
  given: Decimal[] | null;
}

compare("barbell-plates", (input: Input | Record<string, never>) => {
  if (!("loads" in input)) return BARBELL_PLATES_SIZES;
  const { loads, bar, given } = input as Input;
  const takenOut = given ?? barbellPlatesFewest(loads, bar);
  return {
    takenOut,
    sides: loads.map((load) => ({
      makes: barbellPlatesMakes(load, bar),
      side: barbellPlatesSide(load, bar, takenOut),
    })),
    used: barbellPlatesUsed(loads, bar, takenOut),
  };
});
