import { expect, it } from "vitest";
import { addDays, dayNumber, mondayOf } from "../../src/rules/days";
import { frenchDay } from "../../src/rules/french";
import { compare } from "../comparison/compare";

compare("days", ({ day, formats }: { day: string; formats: string[] }) => ({
  number: dayNumber(day),
  monday: mondayOf(day),
  moved: [-366, -84, -1, 0, 1, 7, 31, 365].map((days) => addDays(day, days)),
  french: formats.map((format) => frenchDay(day, format)),
}));

it("refuses a format it does not know", () => {
  expect(() => frenchDay("2026-12-23", "dd/MM/yyyy")).toThrow(RangeError);
});
