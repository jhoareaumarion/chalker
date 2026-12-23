import { Decimal } from "./decimal";

// Kilograms.cs: a load as an athlete types it.

export const KILOGRAMS_MAX = Decimal.of(500);

export type KilogramsProblem = "notANumber" | "tooPrecise" | "outOfRange";

/** A value typed, or 0 and the problem with it. */
export interface ParsedNumber {
  readonly value: Decimal;
  readonly problem: KilogramsProblem | null;
}

/** A load that is not blank, trimmed: above 0 (or 0 when allowed), at most 500 kg, up to 2 decimals, comma or point. */
export function kilogramsParse(text: string, allowZero = false): ParsedNumber {
  return parseNumber(text, KILOGRAMS_MAX, allowZero);
}

/** What `Kilograms.Parse` and `Quantity.Parse` have in common. */
export function parseNumber(text: string, max: Decimal, allowZero: boolean): ParsedNumber {
  // The site fails on a digit of another script or a line break at the end, which its \d and $ accept.
  if (!/^\d{1,6}([.,]\d{1,6})?$/.test(text)) return { value: Decimal.of(0), problem: "notANumber" };
  const value = Decimal.of(text.replace(",", "."));
  if ((value.equals(0) && !allowZero) || value.greaterThan(max)) {
    return { value: Decimal.of(0), problem: "outOfRange" };
  }
  return value.scale > 2 ? { value: Decimal.of(0), problem: "tooPrecise" } : { value, problem: null };
}
