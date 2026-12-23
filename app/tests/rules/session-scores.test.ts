import type { AmrapPart, EmomPart, ForTimePart } from "../../src/rules/session";
import { type LineFields, newPartFields, type PartFields } from "../../src/rules/session-fields";
import {
  sessionInputLineCount,
  sessionInputLineUnit,
  sessionInputPlannedFields,
  sessionInputRoundCounts,
  sessionInputScore,
  sessionInputSetCounts,
  sessionInputSpread,
  sessionInputSumOfSets,
} from "../../src/rules/session-input";
import { compare } from "../comparison/compare";
import { newId } from "../comparison/made-up";

type Input =
  | { lines: LineFields[]; times: string | null }
  | { extraReps: number; counts: number[] }
  | { planned: AmrapPart | ForTimePart | EmomPart; score?: PartFields };

compare("session-scores", (input: Input) => {
  if ("lines" in input) {
    const { lines, times } = input;
    return {
      ...sessionInputRoundCounts(lines),
      sets: lines.map(sessionInputSetCounts),
      lines: lines.map(sessionInputLineCount),
      units: lines.map(sessionInputLineUnit),
      sum: sessionInputSumOfSets(newPartFields("emom", { movements: lines, times })),
    };
  }
  if ("counts" in input) return { spread: sessionInputSpread(input.extraReps, input.counts) };
  if (!input.score) return sessionInputPlannedFields(input.planned);
  const { scored, errors } = sessionInputScore(input.planned, input.score, newId);
  return { scored: scored && { ...scored, id: null }, errors };
});
