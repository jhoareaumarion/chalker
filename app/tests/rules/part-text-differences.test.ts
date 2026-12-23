import { describe, expect, it } from "vitest";
import type { BenchmarkLine } from "../../src/rules/benchmark-catalogue";
import type { PrescriptionDifference } from "../../src/rules/benchmark-prescription";
import { partTextMarkedLine, partTextWords } from "../../src/rules/part-text-differences";
import type { PartLine } from "../../src/rules/session";
import { compare } from "../comparison/compare";
import { line, movement, movements } from "../comparison/made-up";
import { markedHtml, quantityText } from "./part-text-written";

type Input =
  | { difference: PrescriptionDifference }
  | {
      line: string;
      sets: PartLine;
      differences: readonly PrescriptionDifference[];
      prescribed: BenchmarkLine | null;
    };

const WORDS = {
  duration: "Duration",
  timeCap: "TimeCap",
  intervalSeconds: "IntervalSeconds",
  intervalCount: "IntervalCount",
  times: "Times",
  movement: "Movement",
  sets: "Sets",
  reps: "Reps",
  load: "Load",
  quantity: "Quantity",
  added: "Added",
  removed: "Removed",
} as const;

compare("part-text-differences", (input: Input) => {
  if ("difference" in input) {
    const { key, movement } = partTextWords(input.difference);
    return movement === null ? `Diff.${WORDS[key]}` : `Diff.${WORDS[key]}(${movement})`;
  }
  const { line, sets, differences, prescribed } = input;
  return markedHtml(partTextMarkedLine(line, sets, movements, differences, prescribed, quantityText));
});

describe("partTextMarkedLine", () => {
  it("takes a name with the signs of an expression as it is written", () => {
    const sets = line("Thruster", [21]) as PartLine;
    const named = new Map([[sets[0].movementId, { ...movement("Thruster"), name: "Press (a+b)" }]]);
    const replaced: PrescriptionDifference = {
      change: "movement",
      line: 0,
      movement: "Thruster",
      prescribed: null,
      unit: null,
    };

    const { pieces } = partTextMarkedLine("21 Press (a+b)", sets, named, [replaced], null, quantityText);

    expect(pieces).toStrictEqual([
      { text: "21 ", changed: false },
      { text: "Press (a+b)", changed: true },
    ]);
  });
});
