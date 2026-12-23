import { expect, it } from "vitest";
import { kilogramsParse } from "../../src/rules/kilograms";
import {
  QUANTITY_UNITS,
  type QuantityUnit,
  quantityCode,
  quantityFromCode,
  quantityMax,
  quantityParse,
} from "../../src/rules/quantity";
import { type StandardKind, standardsFor, standardsValues } from "../../src/rules/standards";
import { compare } from "../comparison/compare";

type Input =
  | { text: string }
  | { codes: (string | null)[] }
  | { kinds: StandardKind[] }
  | { implements: (string[] | null)[]; units: (QuantityUnit | null)[] };

compare("quantities", (input: Input) => {
  if ("text" in input) {
    return {
      quantities: QUANTITY_UNITS.map(({ unit }) => quantityParse(input.text, unit)),
      load: kilogramsParse(input.text),
      loadOrZero: kilogramsParse(input.text, true),
    };
  }
  if ("codes" in input) {
    return {
      units: input.codes.map(quantityFromCode),
      all: QUANTITY_UNITS.map(({ unit }) => ({ unit, code: quantityCode(unit), max: quantityMax(unit) })),
    };
  }
  if ("kinds" in input) return input.kinds.map(standardsValues);
  return input.implements.map((names) => input.units.map((unit) => standardsFor(names, unit)));
});

// The site answers with an error page: its \d takes any digit of Unicode and its $ a line break, which are then no number.
it.each(["\u0665", "5\u0665", "5\n"])("%j is not a number", (text) => {
  expect(quantityParse(text, "cal").problem).toBe("notANumber");
  expect(kilogramsParse(text).problem).toBe("notANumber");
});
