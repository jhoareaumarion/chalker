import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import {
  MUSCLE_VOLUME_DAYS,
  muscleVolumeHistoryDays,
  muscleVolumeLevels,
  muscleVolumeOf,
  type ScoredSession,
} from "../../src/rules/muscle-volume";
import { compare } from "../comparison/compare";

interface Input {
  firstDone: string;
  sessions: ScoredSession[];
  today: string;
  muscles: string[];
}

compare("muscle-volume", ({ firstDone, sessions, today, muscles }: Input) => {
  const historyDays = muscleVolumeHistoryDays(firstDone, today);
  const volume = muscleVolumeOf(sessions, today, historyDays);
  return { historyDays, volume, levels: muscleVolumeLevels(volume, muscles) };
});

it("is the sum of the scores per week of history", () => {
  const sessions = [
    { performedOn: "2026-12-15", scores: { quads: Decimal.of(6) } },
    { performedOn: "2026-12-05", scores: { quads: Decimal.of(8) } },
    { performedOn: "2026-11-24", scores: { quads: Decimal.of(30) } },
  ];
  expect(muscleVolumeOf(sessions, "2026-12-15", 14)).toStrictEqual({ quads: Decimal.of(7) });
  expect(MUSCLE_VOLUME_DAYS).toBe(21);
});
