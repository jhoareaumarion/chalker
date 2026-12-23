import { addDays, type Day } from "./days";
import { Decimal } from "./decimal";
import type { MuscleLevels } from "./movement-catalogue";
import { muscleFatigueEstimate } from "./muscle-fatigue";
import { musclePriorityLevels } from "./muscle-priority";
import { MUSCLE_VOLUME_DAYS, muscleVolumeHistoryDays, muscleVolumeOf } from "./muscle-volume";
import type { Session } from "./session";
import { type SessionMap, sessionMapLevelsOf, sessionMapWork } from "./session-map";
import { type MuscleScores, muscleScoreOf, muscleScoresSum } from "./session-muscles";
import { compareText } from "./strings";

// MuscleReview.cs of the site, and what its page and the tile Muscles of the home page make of it: the estimated fatigue
// and the weekly volume of each muscle (ADR 0039), from the done sessions of the last 21 days, never stored.

export interface MuscleReview {
  readonly hasSessions: boolean;
  readonly historyDays: number;
  readonly volume: MuscleScores;
  readonly fatigue: MuscleScores;
  /** The sessions that worked each muscle of the map, the most recent first; empty without a done session. */
  readonly worked: Readonly<Record<string, readonly MuscleReviewWorkedSession[]>>;
}

/** A session that worked a muscle: its score for that muscle and the movements that gave it, the most first. */
export interface MuscleReviewWorkedSession {
  readonly id: string;
  readonly performedOn: Day;
  readonly performedAt: string;
  readonly score: Decimal;
  readonly movements: readonly MuscleReviewWorkedMovement[];
}

/** A movement that worked a muscle in a session; principal when the catalogue says so. */
export interface MuscleReviewWorkedMovement {
  readonly name: string;
  readonly principal: boolean;
  readonly score: Decimal;
}

/**
 * The review of a day. `firstDone` is the day of the athlete's first session that is not planned, null without one;
 * `sessions` holds at least those of the last `MUSCLE_VOLUME_DAYS` days: the others, and the plans, are left out here.
 */
export function muscleReviewLoad(
  firstDone: Day | null,
  sessions: readonly Session[],
  map: SessionMap,
  today: Day,
  muscles: readonly string[],
): MuscleReview {
  if (firstDone === null) return { hasSessions: false, historyDays: 0, volume: {}, fatigue: {}, worked: {} };

  const from = addDays(today, 1 - MUSCLE_VOLUME_DAYS);
  // Each session is scored with the records as of its date.
  const scored = sessions
    .filter((s) => !s.isPlanned && s.performedOn >= from && s.performedOn <= today)
    .sort((a, b) => compareText(b.performedOn, a.performedOn) || compareText(b.performedAt, a.performedAt))
    .map((session) => {
      const work = sessionMapWork(map, session.parts, session.performedOn);
      return { session, work, performedOn: session.performedOn, scores: muscleScoresSum(work.map((w) => w.scores)) };
    });

  const workedBy = (muscle: string): readonly MuscleReviewWorkedSession[] =>
    scored.flatMap(({ session: { id, performedOn, performedAt }, work }) => {
      const movements = work
        .map(({ movementId, scores }) => ({
          name: map.movements.get(movementId)?.name ?? "",
          principal: sessionMapLevelsOf(map, movementId)?.principal.includes(muscle) === true,
          score: muscleScoreOf(scores, muscle),
        }))
        .filter((m) => m.score.greaterThan(0))
        .sort((a, b) => b.score.compare(a.score));
      const score = movements.reduce((sum, m) => sum.plus(m.score), Decimal.of(0));
      return movements.length > 0 ? [{ id, performedOn, performedAt, score, movements }] : [];
    });

  const historyDays = muscleVolumeHistoryDays(firstDone, today);
  return {
    hasSessions: true,
    historyDays,
    volume: muscleVolumeOf(scored, today, historyDays),
    fatigue: muscleFatigueEstimate(scored, today),
    worked: Object.fromEntries(muscles.map((m) => [m, workedBy(m)])),
  };
}

/** The volume is averaged over fewer days than its window. */
export const muscleReviewProvisional = (review: MuscleReview): boolean => review.historyDays < MUSCLE_VOLUME_DAYS;

/** The muscles to strengthen first; null when none, and always null without a done session. */
export const muscleReviewPriority = (review: MuscleReview, muscles: readonly string[]): MuscleLevels | null =>
  review.hasSessions ? musclePriorityLevels(review.volume, review.fatigue, muscles) : null;

/** The muscles that the page lists under « Aucun »: those that the levels of the volume leave out. */
export const musclesModelUntouched = (volume: MuscleLevels | null, muscles: readonly string[]): readonly string[] =>
  muscles.filter((m) => ![volume?.principal, volume?.secondary, volume?.support].some((level) => level?.includes(m)));

/** The muscles that the tile of the home page names: the highest level of the priority that has some. */
export const progressionMusclesToStrengthen = (priority: MuscleLevels | null): readonly string[] | null =>
  priority && ([priority.principal, priority.secondary, priority.support].find((level) => level.length > 0) ?? null);
