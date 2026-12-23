import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { compare } from "../comparison/compare";

type Input = { load: Decimal; reps: number } | { a: Decimal; b: Decimal; decimals: number } | { value: number };

/** Null when the result does not fit, as the C# writes it. */
function attempt(operation: () => Decimal): Decimal | null {
  try {
    return operation();
  } catch (error) {
    if (error instanceof RangeError) return null;
    throw error;
  }
}

compare("decimals", (input: Input) => {
  if ("value" in input) return Decimal.fromDouble(input.value);
  if ("load" in input) {
    const { load, reps } = input;
    const max = load.times(30 + reps).dividedBy(30);
    const epley = Decimal.of(reps).dividedBy(30).plus(1);
    return {
      max,
      down: load.times(epley).dividedBy(epley).dividedBy(Decimal.of("2.5")).floor().times(Decimal.of("2.5")),
      percent: load.times(100).dividedBy(max),
    };
  }
  const { a, b, decimals } = input;
  const small = [a, b].every((n) => n.lessThan(1_000_000) && n.greaterThan(-1_000_000));
  return {
    plus: attempt(() => a.plus(b)),
    minus: attempt(() => a.minus(b)),
    times: attempt(() => a.times(b)),
    dividedBy: attempt(() => a.dividedBy(b)),
    remainder: small ? a.remainder(b) : null,
    awayFromZero: a.round(decimals, "awayFromZero"),
    toEven: a.round(decimals, "toEven"),
    floor: a.floor(),
    compared: a.compare(b),
  };
});

it("refuses what would lose a digit or compare the wrong thing", () => {
  expect(() => Decimal.of(2.5)).toThrow(RangeError);
  expect(() => Decimal.of("2,5")).toThrow(RangeError);
  expect(() => Decimal.of(1).dividedBy(0)).toThrow(RangeError);
  expect(() => Decimal.of(1) < Decimal.of(2)).toThrow(TypeError);
});

it("has one form per value", () => {
  expect(Decimal.of("100.00")).toStrictEqual(Decimal.of(100));
  expect(Decimal.of("-0.50").toString()).toBe("-0.5");
  expect(Decimal.of("0.05").toString()).toBe("0.05");
});
