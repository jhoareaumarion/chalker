import { type Day, dayNumber } from "./days";
import { Decimal } from "./decimal";
import type { MuscleLevels } from "./movement-catalogue";
import { type MuscleScores, type MuscleThresholds, muscleScoresSum, sessionMusclesLevels } from "./session-muscles";

// MuscleVolume.cs: how much each muscle was trained lately (ADR 0039), as an average per week. The values are
// conventions, not measurements (docs/reference/muscle-volume.md).

/** A done session as the volume and the fatigue read it. */
export interface ScoredSession {
  readonly performedOn: Day;
  readonly scores: MuscleScores;
}

/** The calendar days that count, today included. */
export const MUSCLE_VOLUME_DAYS = 21;

/** The fewest days the weekly average is divided over, so that one session is not extrapolated. */
export const MUSCLE_VOLUME_MIN_DAYS = 7;

/** The weekly volume at which the priority of a muscle falls to nothing. */
export const MUSCLE_VOLUME_FULL = Decimal.of(10);

/** The weekly volume from which it is high (principal), medium (secondary) and low (support): any work at all. */
export const MUSCLE_VOLUME_THRESHOLDS: MuscleThresholds = {
  principal: Decimal.of(10),
  secondary: Decimal.of(5),
  support: Decimal.of("0.001"),
};

/**
 * The days the average is taken over: those since the first done session, today included, between
 * `MUSCLE_VOLUME_MIN_DAYS` and `MUSCLE_VOLUME_DAYS`. Fewer than `MUSCLE_VOLUME_DAYS` make the volume provisional.
 */
export const muscleVolumeHistoryDays = (firstDone: Day, today: Day): number =>
  Math.min(Math.max(dayNumber(today) - dayNumber(firstDone) + 1, MUSCLE_VOLUME_MIN_DAYS), MUSCLE_VOLUME_DAYS);

/** The weekly volume of each muscle that was worked; the sessions out of the window are ignored. */
export function muscleVolumeOf(sessions: readonly ScoredSession[], today: Day, historyDays: number): MuscleScores {
  const counted = sessions.filter(({ performedOn }) => {
    const age = dayNumber(today) - dayNumber(performedOn);
    return age >= 0 && age < MUSCLE_VOLUME_DAYS;
  });
  const weeks = Decimal.of(historyDays).dividedBy(7);
  const total = muscleScoresSum(counted.map((s) => s.scores));
  return Object.fromEntries(Object.entries(total).map(([muscle, score]) => [muscle, score.dividedBy(weeks)]));
}

/** The levels of a weekly volume; null when no muscle was worked. The muscles it leaves out have none. */
export const muscleVolumeLevels = (volume: MuscleScores, muscles: readonly string[]): MuscleLevels | null =>
  sessionMusclesLevels(volume, MUSCLE_VOLUME_THRESHOLDS, muscles);
