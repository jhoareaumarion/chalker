import {
  type BenchmarkComparisonAttempt,
  benchmarkComparisonBest,
  benchmarkComparisonBestOfEachVersion,
  benchmarkComparisonCompare,
  benchmarkComparisonOf,
  benchmarkComparisonResultIsFirst,
  benchmarkComparisonRoundReps,
  benchmarkComparisonTotalReps,
} from "../../src/rules/benchmark-comparison";
import type { SessionPart } from "../../src/rules/session";
import { compare } from "../comparison/compare";

type Input =
  | { attempts: readonly BenchmarkComparisonAttempt[]; of?: number }
  | { result: SessionPart; others: readonly SessionPart[] };

compare("benchmark-comparisons", (input: Input) => {
  if ("result" in input) {
    const { result, others } = input;
    return {
      differences: others.map((other) => benchmarkComparisonCompare(result, other)),
      roundReps: result.type === "amrap" ? benchmarkComparisonRoundReps(result) : null,
      totalReps: result.type === "amrap" ? benchmarkComparisonTotalReps(result) : null,
    };
  }

  const { attempts, of } = input;
  const place = (attempt: BenchmarkComparisonAttempt | null) => (attempt === null ? null : attempts.indexOf(attempt));
  if (of === undefined) {
    return {
      best: place(benchmarkComparisonBest(attempts)),
      ofEachVersion: [...benchmarkComparisonBestOfEachVersion(attempts)],
    };
  }

  const attempt = attempts[of] as BenchmarkComparisonAttempt;
  const result = benchmarkComparisonOf(attempt, attempts);
  return {
    previous: place(result.previous),
    best: place(result.best),
    isFirst: benchmarkComparisonResultIsFirst(result),
    isNewBest: result.isNewBest,
    vsPrevious: result.vsPrevious,
    vsBest: result.vsBest,
  };
});
