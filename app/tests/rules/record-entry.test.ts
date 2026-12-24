import { describe, expect, it } from "vitest";
import { savedRecordOf } from "../../src/rules/record-entry";
import { weightOfDayOf } from "../../src/rules/weight-of-day";
import { record } from "../comparison/made-up";
import { weight } from "../storage/made-up";

// Lifts/Lift.cshtml.cs of the site, `?saved=`: the outcome is that of PrRules.OnEntry, among the records of its rep count.

describe("a record just saved", () => {
  const former = record("Back squat", 1, 100, "2026-12-01");
  const other = record("Back squat", 3, 150, "2026-12-01");
  const saved = record("Back squat", 1, 105, "2026-12-10");

  it("is told against the records of its rep count alone", () => {
    expect(savedRecordOf(saved.id, [former, other, saved], null)).toEqual({
      record: saved,
      outcome: { kind: "newPr", previous: former },
      weightKg: null,
    });
  });

  it("has the weight of its day", () => {
    const weights = weightOfDayOf([{ ...weight, measuredOn: "2026-12-09" }]);
    expect(savedRecordOf(saved.id, [saved], weights)?.weightKg?.toString()).toBe("74.2");
  });

  it("is nothing once deleted", () => {
    expect(savedRecordOf("gone", [former], null)).toBeNull();
  });
});
