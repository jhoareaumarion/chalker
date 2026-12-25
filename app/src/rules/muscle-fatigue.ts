import { type Day, dayNumber } from "./days";
import { Decimal } from "./decimal";
import type { MuscleLevels } from "./movement-catalogue";
import type { ScoredSession } from "./muscle-volume";
import { type MuscleScores, type MuscleThresholds, muscleScoresSum, sessionMusclesLevels } from "./session-muscles";

// MuscleFatigue.cs: how fatigued each muscle is estimated to be (ADR 0036). The values are conventions, not
// measurements: to change one, docs/how-to/tune-the-fatigue-estimate.md.

/** A score loses half of its weight in this many days. The site keeps 1.5: an accepted difference (#1267). */
export const MUSCLE_FATIGUE_HALF_LIFE_DAYS = 1;

/** The calendar days that count, today included. */
export const MUSCLE_FATIGUE_DAYS = 7;

/** The fatigue from which it is high (principal), moderate (secondary) and light (support). */
export const MUSCLE_FATIGUE_THRESHOLDS: MuscleThresholds = {
  principal: Decimal.of(10),
  secondary: Decimal.of(5),
  support: Decimal.of(2),
};

/** The levels of the fatigue, or null when no muscle reaches one. */
export const muscleFatigueOf = (
  sessions: readonly ScoredSession[],
  today: Day,
  muscles: readonly string[],
  halfLifeDays = MUSCLE_FATIGUE_HALF_LIFE_DAYS,
): MuscleLevels | null =>
  sessionMusclesLevels(muscleFatigueEstimate(sessions, today, halfLifeDays), MUSCLE_FATIGUE_THRESHOLDS, muscles);

/**
 * The fatigue of each muscle that was worked; the sessions out of the window are ignored. Only the comparison with the
 * C# gives another half-life than the app's: that of the site.
 */
export function muscleFatigueEstimate(
  sessions: readonly ScoredSession[],
  today: Day,
  halfLifeDays = MUSCLE_FATIGUE_HALF_LIFE_DAYS,
): MuscleScores {
  return muscleScoresSum(
    sessions.flatMap(({ performedOn, scores }) => {
      const age = dayNumber(today) - dayNumber(performedOn);
      if (age < 0 || age >= MUSCLE_FATIGUE_DAYS) return [];
      // With the half-life of the site, the same double as Math.Pow of the C# for each of the seven ages: the cases hold them all.
      const left = Decimal.fromDouble(0.5 ** (age / halfLifeDays));
      return [Object.fromEntries(Object.entries(scores).map(([muscle, score]) => [muscle, score.times(left)]))];
    }),
  );
}
