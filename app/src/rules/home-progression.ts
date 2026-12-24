import { Decimal } from "./decimal";
import {
  type MuscleReview,
  muscleReviewPriority,
  muscleReviewProvisional,
  progressionMusclesToStrengthen,
} from "./muscle-review";
import { type PrToAttempt, prToAttemptGain } from "./prs-to-attempt";
import type { Skill, Skillset } from "./skill-catalogue";
import { type SkillProgress, skillProgressLevelOf, skillProgressNext } from "./skill-progress";

// « Progression » of the home page of the site (Index.cshtml.cs and _Progression.cshtml; ADR 0064 section 4). The line
// « Force » is `homeStrengthOf`.

/** The expected gain of the PR to attempt, in whole percents. */
export const homeGainPercent = (best: PrToAttempt): number =>
  prToAttemptGain(best).times(Decimal.of(100)).round(0, "awayFromZero").toInteger();

export interface HomeSkill {
  readonly achieved: number;
  readonly total: number;
  /** Null once every skill is achieved. */
  readonly next: Skill | null;
  /** The best set of the next skill, when it is started. */
  readonly best: number | null;
}

/** `skillsets` are in the athlete's order, `total` the number of skills of the tree. */
export function homeSkillOf(progress: SkillProgress, skillsets: readonly Skillset[], total: number): HomeSkill {
  const next = skillProgressNext(progress, skillsets);
  return {
    achieved: progress.achieved.size,
    total,
    next,
    best: next ? skillProgressLevelOf(progress, next) : null,
  };
}

/** `muscles` are those of the map. */
export function homeMusclesOf(review: MuscleReview, muscles: readonly string[]) {
  const priority = muscleReviewPriority(review, muscles);
  return {
    hasSessions: review.hasSessions,
    historyDays: review.historyDays,
    provisional: review.hasSessions && muscleReviewProvisional(review),
    priority,
    toStrengthen: progressionMusclesToStrengthen(priority),
  };
}

export type HomeMuscles = ReturnType<typeof homeMusclesOf>;
