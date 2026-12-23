import { Decimal } from "./decimal";
import { KILOGRAMS_MAX, type ParsedNumber, parseNumber } from "./kilograms";

// Quantity.cs: the units of a movement line, and a value as typed.

export type QuantityUnit = "kg" | "cal" | "calPerHour" | "m" | "cm" | "second" | "minute";

/** The units in the order of the C# enum and of the form, with the code that is stored and displayed. */
export const QUANTITY_UNITS: readonly { readonly unit: QuantityUnit; readonly code: string }[] = [
  { unit: "kg", code: "kg" },
  { unit: "cal", code: "cal" },
  { unit: "calPerHour", code: "cal/h" },
  { unit: "m", code: "m" },
  { unit: "cm", code: "cm" },
  { unit: "second", code: "s" },
  { unit: "minute", code: "min" },
];

const CODES = Object.fromEntries(QUANTITY_UNITS.map(({ unit, code }) => [unit, code])) as Record<QuantityUnit, string>;

export const quantityCode = (unit: QuantityUnit) => CODES[unit];

export const quantityFromCode = (code: string | null): QuantityUnit | null =>
  QUANTITY_UNITS.find((u) => u.code === code)?.unit ?? null;

/** The largest value a unit takes. */
export function quantityMax(unit: QuantityUnit): Decimal {
  if (unit === "kg") return KILOGRAMS_MAX;
  return Decimal.of(unit === "cm" ? 200 : "99999.99");
}

/** A value that is not blank: above 0, at most `quantityMax`, up to 2 decimals; spaces between thousands are ignored. */
export const quantityParse = (text: string, unit: QuantityUnit): ParsedNumber =>
  parseNumber(text.replace(/[ \u00a0\u202f]/g, ""), quantityMax(unit), false);
