import { Decimal } from "./decimal";
import type { MuscleLevels } from "./movement-catalogue";
import { MUSCLE_FATIGUE_THRESHOLDS } from "./muscle-fatigue";
import { MUSCLE_VOLUME_FULL } from "./muscle-volume";
import { type MuscleScores, type MuscleThresholds, muscleScoreOf, sessionMusclesLevels } from "./session-muscles";

// MusclePriority.cs: which muscles to strengthen first (ADR 0039), both little trained and little fatigued. A
// convention: the screens call it a suggestion, never a measure.

/** The priority from which it is high (principal), medium (secondary) and low (support). */
export const MUSCLE_PRIORITY_THRESHOLDS: MuscleThresholds = {
  principal: Decimal.of("0.6"),
  secondary: Decimal.of("0.3"),
  support: Decimal.of("0.1"),
};

/** From 0 to 1: what is left before the full volume, times what is left before the high fatigue. */
export const musclePriorityOf = (volume: Decimal, fatigue: Decimal): Decimal =>
  left(volume, MUSCLE_VOLUME_FULL).times(left(fatigue, MUSCLE_FATIGUE_THRESHOLDS.principal));

/** The levels of every muscle of the map; null when none reaches the lowest. A muscle missing from one counts 0 there. */
export const musclePriorityLevels = (
  volume: MuscleScores,
  fatigue: MuscleScores,
  muscles: readonly string[],
): MuscleLevels | null =>
  sessionMusclesLevels(
    Object.fromEntries(muscles.map((m) => [m, musclePriorityOf(muscleScoreOf(volume, m), muscleScoreOf(fatigue, m))])),
    MUSCLE_PRIORITY_THRESHOLDS,
    muscles,
  );

function left(value: Decimal, full: Decimal): Decimal {
  const share = Decimal.of(1).minus(value.dividedBy(full));
  return share.lessThan(0) ? Decimal.of(0) : share;
}
