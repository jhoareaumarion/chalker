import { Decimal } from "./decimal";
import type { MuscleLevels } from "./movement-catalogue";
import {
  emomPartTotalSeconds,
  type PartMovement,
  type SessionPart,
  sessionPartCanBeWarmup,
  sessionPartRoundsOf,
} from "./session";

// SessionMuscles.cs: the muscles a session worked (ADR 0020), worked out on each view and never stored.

/** The lowest score of each level of a muscle map. */
export interface MuscleThresholds {
  readonly principal: Decimal;
  readonly secondary: Decimal;
  readonly support: Decimal;
}

/** A score by muscle; a muscle that was not worked is missing: read one with `muscleScoreOf`. */
export type MuscleScores = Readonly<Record<string, Decimal>>;

/** What one movement of a session gave to each muscle it worked. */
export interface MovementWork {
  readonly movementId: string;
  readonly scores: MuscleScores;
}

/** The effort factor of a set, from its movement, reps and load (`setEffortFactor`). */
export type EffortOfSet = (movementId: string, reps: number | null, loadKg: Decimal | null) => Decimal;

/** The scores from which a muscle of one session is principal, secondary and support. */
export const SESSION_MUSCLES_THRESHOLDS: MuscleThresholds = {
  principal: Decimal.of(5),
  secondary: Decimal.of(3),
  support: Decimal.of(1),
};

/** An AMRAP, For Time or EMOM counts one set per this many seconds, shared between its movements. */
const SECONDS_PER_SET = 120;

const NOTHING = Decimal.of(0);
const HALF = Decimal.of("0.5");

/** `scores.GetValueOrDefault(muscle)`: 0 for a muscle that was not worked. */
export const muscleScoreOf = (scores: MuscleScores, muscle: string): Decimal =>
  (Object.hasOwn(scores, muscle) ? scores[muscle] : undefined) ?? NOTHING;

/** The sum of scores by muscle, added in their order. */
export function muscleScoresSum(all: Iterable<MuscleScores>): MuscleScores {
  const total = new Map<string, Decimal>();
  for (const scores of all) {
    for (const [muscle, score] of Object.entries(scores)) add(total, muscle, score);
  }
  return Object.fromEntries(total);
}

/**
 * The levels of a session, each in the order of `muscles`, those of the map (`MovementCatalogue.Muscles`); null when no
 * muscle reaches a level. See `sessionMusclesScores` for the others.
 */
export const sessionMusclesOf = (
  parts: readonly SessionPart[],
  levels: (movementId: string) => MuscleLevels | null,
  isRest: (movementId: string) => boolean,
  effort: EffortOfSet,
  muscles: readonly string[],
  skipWarmups = true,
): MuscleLevels | null =>
  sessionMusclesLevels(
    sessionMusclesScores(parts, levels, isRest, effort, skipWarmups),
    SESSION_MUSCLES_THRESHOLDS,
    muscles,
  );

/** The levels of muscle scores; null when no muscle reaches the lowest threshold. */
export function sessionMusclesLevels(
  scores: MuscleScores,
  thresholds: MuscleThresholds,
  muscles: readonly string[],
): MuscleLevels | null {
  // Shares such as thirds are not exact in decimal: rounded before they are compared with the thresholds.
  const rounded = new Map(muscles.map((m) => [m, muscleScoreOf(scores, m).round(6, "toEven")]));
  const between = (from: Decimal, below: Decimal | null) =>
    muscles.filter((m) => {
      const score = rounded.get(m) ?? NOTHING;
      return !score.lessThan(from) && (below === null || score.lessThan(below));
    });
  const result: MuscleLevels = {
    principal: between(thresholds.principal, null),
    secondary: between(thresholds.secondary, thresholds.principal),
    support: between(thresholds.support, thresholds.secondary),
  };
  return result.principal.length + result.secondary.length + result.support.length > 0 ? result : null;
}

/**
 * The score of each muscle a session worked. `levels` gives those of a movement, null for one without (added by an
 * athlete), which adds nothing; `isRest` tells the rest entry, which takes no share.
 */
export const sessionMusclesScores = (
  parts: readonly SessionPart[],
  levels: (movementId: string) => MuscleLevels | null,
  isRest: (movementId: string) => boolean,
  effort: EffortOfSet,
  skipWarmups = true,
): MuscleScores =>
  muscleScoresSum(
    countedSets(parts, isRest, effort, skipWarmups).map(({ movementId, sets }) => scoresOf(levels(movementId), sets)),
  );

/**
 * What each movement gave to the muscles it worked, from the same sets as `sessionMusclesScores`, in the order the
 * movements come. A movement that worked no muscle is left out.
 */
export function sessionMusclesWork(
  parts: readonly SessionPart[],
  levels: (movementId: string) => MuscleLevels | null,
  isRest: (movementId: string) => boolean,
  effort: EffortOfSet,
  skipWarmups = true,
): readonly MovementWork[] {
  const work = new Map<string, MuscleScores[]>();
  for (const { movementId, sets } of countedSets(parts, isRest, effort, skipWarmups)) {
    const scores = scoresOf(levels(movementId), sets);
    if (Object.keys(scores).length === 0) continue;
    const found = work.get(movementId);
    if (found) found.push(scores);
    else work.set(movementId, [scores]);
  }
  return [...work].map(([movementId, scores]) => ({ movementId, scores: muscleScoresSum(scores) }));
}

/** What a number of sets of a movement gives each muscle: its factor times the sets. Support gives nothing. */
function scoresOf(levels: MuscleLevels | null, sets: Decimal): MuscleScores {
  const scores = new Map<string, Decimal>();
  for (const muscle of levels?.principal ?? []) add(scores, muscle, sets);
  for (const muscle of levels?.secondary ?? []) add(scores, muscle, HALF.times(sets));
  return Object.fromEntries(scores);
}

function add(total: Map<string, Decimal>, muscle: string, score: Decimal) {
  total.set(muscle, (total.get(muscle) ?? NOTHING).plus(score));
}

interface CountedSets {
  readonly movementId: string;
  readonly sets: Decimal;
}

/** The sets that count, as the number of sets of each movement weighted by their effort, in the order of the parts. */
function countedSets(
  parts: readonly SessionPart[],
  isRest: (movementId: string) => boolean,
  effort: EffortOfSet,
  skipWarmups: boolean,
): readonly CountedSets[] {
  const effortOf = (set: PartMovement) =>
    effort(set.movementId, set.reps, set.quantities.find((q) => q.unit === "kg" && !q.pair)?.value ?? null);

  return parts.flatMap((part): readonly CountedSets[] => {
    const skips = skipWarmups && sessionPartCanBeWarmup(part);
    if (skips && part.isWarmup) return [];

    if (part.type === "strength") {
      return part.sets
        .filter((s) => !skips || !s.isWarmup)
        .map(({ movementId, reps, loadKg }) => ({
          movementId,
          sets: effort(movementId, reps, loadKg).times(part.times),
        }));
    }

    const lines = part.movements.filter((m) => (!skips || !m.isWarmup) && !isRest(m.movementId));
    if (part.type === "accessory") {
      return lines.map((set) => ({
        movementId: set.movementId,
        sets: effortOf(set).times(sessionPartRoundsOf(part, set)),
      }));
    }

    // A movement counts once in its part even on several lines (ADR 0015).
    const movements = new Map<string, PartMovement[]>();
    for (const line of lines) {
      const sets = movements.get(line.movementId);
      if (sets) sets.push(line);
      else movements.set(line.movementId, [line]);
    }
    const share = Decimal.of(seconds(part) * part.times).dividedBy(SECONDS_PER_SET);
    return [...movements].map(([movementId, sets]) => ({
      movementId,
      sets: share
        .dividedBy(movements.size)
        .times(sets.reduce((sum, set) => sum.plus(effortOf(set)), NOTHING).dividedBy(sets.length)),
    }));
  });
}

function seconds(part: SessionPart): number {
  switch (part.type) {
    case "amrap":
      return part.durationSeconds;
    case "for_time":
      return part.timeSeconds ?? part.timeCapSeconds ?? 0;
    case "emom":
      return emomPartTotalSeconds(part);
    default:
      return 0;
  }
}
