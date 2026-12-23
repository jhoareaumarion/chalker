import type { BenchmarkLevel } from "./benchmark-catalogue";
import type { Day } from "./days";
import { Decimal } from "./decimal";
import { type AmrapPart, partMovementCount, type SessionPart } from "./session";
import { compareText } from "./strings";

// BenchmarkComparison.cs: an attempt of a benchmark against the athlete's others of the same version (ADR 0047), derived
// on each view, never stored. An attempt is seen as of its date: a later one changes nothing of what an earlier one shows.

/** A difference under this share of the other result's figure, in per cent, is within normal variation. */
export const BENCHMARK_COMPARISON_NORMAL_VARIATION_PERCENT = 6;

/** Which of two results is the one that was capped, when a For Time finished is set against one that was not. */
export type CappedSide =
  | "none"
  | "this"
  | "other"
  /** Both, one counted in reps missing and the other in reps done: neither is better. */
  | "unlike";

/** What a difference counts in. */
export type DifferenceUnit =
  | "seconds"
  | "reps"
  /** The reps missing at the cap: fewer is better. */
  | "repsMissing";

/** One saved attempt of a benchmark version: a part marked with it, on its session's date and time. */
export interface BenchmarkComparisonAttempt {
  readonly on: Day;
  /** "18:30:00". */
  readonly at: string;
  readonly part: SessionPart;
}

/** This attempt against another one, in the part's unit and in per cent of the OTHER attempt's figure. */
export interface BenchmarkComparisonDifference {
  /** 1 when this attempt is better, 0 when equal, -1 when worse. */
  readonly sign: number;
  /** This figure minus the other; null when there is none to tell, and `capped` says why. */
  readonly amount: number | null;
  /** Null when the other figure is 0. */
  readonly percent: Decimal | null;
  readonly unit: DifferenceUnit;
  readonly capped: CappedSide;
  /** Under `BENCHMARK_COMPARISON_NORMAL_VARIATION_PERCENT` of the other figure. */
  readonly normal: boolean;
}

/**
 * What to say of an attempt. `previous` is the latest earlier attempt of its version, `best` the best of the earlier
 * ones: when `isNewBest` it is the best before this attempt. Both are null for a first attempt, as are the differences.
 */
export interface BenchmarkComparisonResult {
  readonly attempt: BenchmarkComparisonAttempt;
  readonly previous: BenchmarkComparisonAttempt | null;
  readonly best: BenchmarkComparisonAttempt | null;
  readonly isNewBest: boolean;
  readonly vsPrevious: BenchmarkComparisonDifference | null;
  readonly vsBest: BenchmarkComparisonDifference | null;
}

export const benchmarkComparisonResultIsFirst = (result: BenchmarkComparisonResult) => result.previous === null;

/** The order attempts happened in: session date, then time, then position of the part in the session. */
export const benchmarkComparisonAttemptOrder = (a: BenchmarkComparisonAttempt, b: BenchmarkComparisonAttempt) =>
  compareText(a.on, b.on) || compareText(a.at, b.at) || a.part.position - b.part.position;

/** The comparison of `attempt` with those of `attempts` of its benchmark version that came before it. */
export function benchmarkComparisonOf(
  attempt: BenchmarkComparisonAttempt,
  attempts: readonly BenchmarkComparisonAttempt[],
): BenchmarkComparisonResult {
  const earlier = attempts
    .filter(
      (a) =>
        a.part.benchmarkKey === attempt.part.benchmarkKey &&
        a.part.benchmarkVersion === attempt.part.benchmarkVersion &&
        benchmarkComparisonAttemptOrder(a, attempt) < 0,
    )
    .toSorted(benchmarkComparisonAttemptOrder);
  const previous = earlier.at(-1) ?? null;
  const best = benchmarkComparisonBest(earlier);
  const isNewBest = best !== null && benchmarkComparisonCompare(attempt.part, best.part).sign > 0;
  return {
    attempt,
    previous,
    best,
    isNewBest,
    vsPrevious: previous && benchmarkComparisonCompare(attempt.part, previous.part),
    vsBest: best && benchmarkComparisonCompare(attempt.part, best.part),
  };
}

const cappedInRepsDone = (part: SessionPart) => part.type === "for_time" && part.repsAtCap !== null;

/**
 * The best of `attempts`, which are of one benchmark version; the earliest on equal results. Null for none. A For Time
 * capped in reps done is the best only when there is no other kind of result.
 */
export function benchmarkComparisonBest(
  attempts: readonly BenchmarkComparisonAttempt[],
): BenchmarkComparisonAttempt | null {
  let ranked = attempts.toSorted(benchmarkComparisonAttemptOrder);
  if (ranked.some((a) => !cappedInRepsDone(a.part))) ranked = ranked.filter((a) => !cappedInRepsDone(a.part));

  let best: BenchmarkComparisonAttempt | null = null;
  for (const attempt of ranked) {
    if (best === null || benchmarkComparisonCompare(attempt.part, best.part).sign > 0) best = attempt;
  }
  return best;
}

/** The parts that are the best of their benchmark version, among `attempts` of one benchmark: one per version. */
export function benchmarkComparisonBestOfEachVersion(
  attempts: readonly BenchmarkComparisonAttempt[],
): ReadonlySet<string> {
  const versions = new Map<BenchmarkLevel | null, BenchmarkComparisonAttempt[]>();
  for (const attempt of attempts) {
    const level = attempt.part.benchmarkVersion;
    const of = versions.get(level);
    if (of) of.push(attempt);
    else versions.set(level, [attempt]);
  }
  return new Set([...versions.values()].flatMap((of) => benchmarkComparisonBest(of)?.part.id ?? []));
}

const noFigure = (sign: number, unit: DifferenceUnit, capped: CappedSide): BenchmarkComparisonDifference => ({
  sign,
  amount: null,
  percent: null,
  unit,
  capped,
  normal: false,
});

/** This result against another of the same type, as the type orders them; parts of another type are equal. */
export function benchmarkComparisonCompare(result: SessionPart, other: SessionPart): BenchmarkComparisonDifference {
  if (result.type === "for_time" && other.type === "for_time") {
    const time = result.timeSeconds;
    const otherTime = other.timeSeconds;
    if (time !== null && otherTime !== null) return figure(otherTime - time, time, otherTime, "seconds");
    if (time !== null) return noFigure(1, "seconds", "other");
    if (otherTime !== null) return noFigure(-1, "seconds", "this");

    const missing = result.repsMissing;
    const otherMissing = other.repsMissing;
    if (missing !== null && otherMissing !== null) {
      return figure(otherMissing - missing, missing, otherMissing, "repsMissing");
    }
    if ((missing !== null && other.repsAtCap !== null) || (result.repsAtCap !== null && otherMissing !== null)) {
      return noFigure(0, "reps", "unlike");
    }
    const done = result.repsAtCap ?? 0;
    const otherDone = other.repsAtCap ?? 0;
    return figure(done - otherDone, done, otherDone, "reps");
  }

  if (result.type === "amrap" && other.type === "amrap") {
    // A part without a score (a plan) counts as 0 rounds and 0 reps.
    const total = benchmarkComparisonTotalReps(result);
    const otherTotal = benchmarkComparisonTotalReps(other);
    const counted = benchmarkComparisonRoundReps(result) > 0 && benchmarkComparisonRoundReps(other) > 0;
    // A score given as a number of reps has 0 rounds: 130 reps is not less than 1 round.
    const order =
      counted && (result.rounds === 0 || other.rounds === 0)
        ? total - otherTotal
        : result.rounds !== other.rounds
          ? (result.rounds ?? 0) - (other.rounds ?? 0)
          : (result.extraReps ?? 0) - (other.extraReps ?? 0);
    // Without a round of counted reps there are no total reps to tell the difference in.
    const found = figure(order, total, otherTotal, "reps");
    return counted ? found : { ...found, amount: null, percent: null, normal: false };
  }

  if (result.type === "emom" && other.type === "emom") {
    const total = result.totalReps ?? 0;
    const otherTotal = other.totalReps ?? 0;
    return figure(total - otherTotal, total, otherTotal, "reps");
  }

  return noFigure(0, "reps", "none");
}

function figure(order: number, value: number, other: number, unit: DifferenceUnit): BenchmarkComparisonDifference {
  const amount = value - other;
  return {
    sign: Math.sign(order),
    amount,
    percent: other === 0 ? null : Decimal.of(amount).times(100).dividedBy(other),
    unit,
    capped: "none",
    // Exact in integers: |amount| / other < 6 / 100.
    normal: other !== 0 && Math.abs(amount) * 100 < BENCHMARK_COMPARISON_NORMAL_VARIATION_PERCENT * other,
  };
}

/** What an AMRAP counts in one round, from the attempt's own lines. A buy-in is not in a round. */
export const benchmarkComparisonRoundReps = (amrap: AmrapPart) =>
  amrap.movements.filter((m) => !m.isBuyIn).reduce((sum, m) => sum + partMovementCount(m.reps, m.quantities), 0);

/** The reps of an AMRAP: rounds × the reps of one round + the extra reps; 0 without a score. */
export const benchmarkComparisonTotalReps = (amrap: AmrapPart) =>
  (amrap.rounds ?? 0) * benchmarkComparisonRoundReps(amrap) + (amrap.extraReps ?? 0);
