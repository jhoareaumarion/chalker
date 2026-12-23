import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import {
  newPrAttemptDismissal,
  prAttemptDismissalIgnore,
  prAttemptDismissalsAfter,
} from "../../src/rules/pr-attempt-dismissal";
import { compare } from "../comparison/compare";
import { CREATED, movement, newId } from "../comparison/made-up";

interface Input {
  movementId: string;
  reps: number;
  estimateKg: Decimal;
  now: string;
  higherKg: Decimal;
  later: string;
}

compare("pr-attempt-dismissals", ({ movementId, reps, estimateKg, now, higherKg, later }: Input) => {
  const ignored = newPrAttemptDismissal(movementId, reps, estimateKg, now, newId);
  return [ignored, prAttemptDismissalIgnore(ignored, higherKg, later)];
});

describe("ignoring PRs to attempt of a lift", () => {
  it("replaces what was ignored at the same rep count, adds the others, and leaves the other lifts", () => {
    const clean = movement("Clean").id;
    const ignored = newPrAttemptDismissal(clean, 1, Decimal.of(80), CREATED, () => "clean x 1");
    const other = newPrAttemptDismissal(movement("Snatch").id, 1, Decimal.of(60), CREATED, () => "snatch x 1");
    const attempts = [
      { reps: 1, estimateKg: Decimal.of(85) },
      { reps: 3, estimateKg: Decimal.of(75) },
    ];

    const after = prAttemptDismissalsAfter([ignored, other], clean, attempts, "later", () => "new");

    expect(after).toStrictEqual([
      { ...ignored, estimateKg: Decimal.of(85), createdAt: "later" },
      other,
      { id: "new", movementId: clean, reps: 3, estimateKg: Decimal.of(75), createdAt: "later" },
    ]);
  });
});
