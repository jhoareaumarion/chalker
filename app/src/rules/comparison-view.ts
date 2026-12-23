import {
  type Benchmark,
  type BenchmarkCatalogue,
  type BenchmarkLevel,
  type BenchmarkVersion,
  benchmarkCatalogueFind,
  benchmarkFits,
  benchmarkVersion,
} from "./benchmark-catalogue";
import {
  BENCHMARK_COMPARISON_NORMAL_VARIATION_PERCENT,
  type BenchmarkComparisonAttempt,
  type BenchmarkComparisonDifference,
  type BenchmarkComparisonResult,
  benchmarkComparisonAttemptOrder,
  benchmarkComparisonOf,
  benchmarkComparisonRoundReps,
  benchmarkComparisonTotalReps,
} from "./benchmark-comparison";
import type { PrescriptionDifference } from "./benchmark-prescription";
import { benchmarkPrescriptionDifferences } from "./benchmark-prescription-rules";
import type { Day } from "./days";
import type { Decimal } from "./decimal";
import { frenchDay, frenchNumber } from "./french";
import type { Movements } from "./movement";
import { type PartTextMarkedLine, partTextMarkedLine, type QuantityText } from "./part-text-differences";
import { type PartLine, type Session, type SessionPart, sessionPartLines } from "./session";
import type { Sex } from "./sex";

// Pages/Sessions/ComparisonView.cs: what the « Comparaison » card of an attempt's page says. The French texts are the
// screen's, by these keys, which are those of the resources of the site (`Cmp.*`).

/** The functions of `PartText` that the card needs. */
export interface ComparisonViewWords {
  /** `PartText.Line`. */
  readonly line: (part: SessionPart, sets: PartLine) => string;
  /** `PartText.QuantityText`. */
  readonly quantity: QuantityText;
}

/** The difference chip of a row: green and upward when better, else neutral and downward. */
export interface ComparisonViewChip {
  readonly better: boolean;
  /** Signed, with the minus sign of French typography: "−24". */
  readonly amount: string;
  readonly unit: "seconds" | "rep" | "reps" | "repMissing" | "repsMissing";
  /** "−8,1"; null when the other figure is 0. */
  readonly percent: string | null;
  readonly normal: boolean;
}

export type ComparisonViewValue =
  /** A For Time stopped by its cap: "Cap 15:00 · 15 reps manquantes". */
  | {
      readonly kind: "capped";
      readonly capSeconds: number;
      readonly count: number;
      readonly counted: "repMissing" | "repsMissing" | "repDone" | "repsDone";
    }
  /** The score of the part (`PartText.Score`). */
  | { readonly kind: "score" };

export type ComparisonViewExtra =
  | { readonly kind: "totalReps"; readonly count: number }
  /** A finished For Time, when a capped one is on the card. */
  | { readonly kind: "finished" };

export interface ComparisonViewRow {
  readonly label: "this" | "previous" | "best" | "bestBefore";
  readonly part: SessionPart;
  readonly value: ComparisonViewValue;
  /** "3 déc.", with the year when it is not that of the attempt shown. */
  readonly date: string;
  readonly extra: ComparisonViewExtra | null;
  readonly modified: boolean;
  /** The lines of a modified attempt that it changes; none on the row of the attempt shown. */
  readonly changes: readonly PartTextMarkedLine[];
  /** The movements of the version that the attempt has not, said after `changes`. */
  readonly removed: readonly string[];
  readonly chip: ComparisonViewChip | null;
  /** Why there is no figure: `Cmp.Gap.*`. */
  readonly gap: "unlike" | "previousCapped" | "previousFinished" | "bestCapped" | "bestFinished" | null;
}

/** The sentence of the card: `Cmp.Verdict.*`. */
export type ComparisonViewVerdict =
  | { readonly stem: "first" }
  | {
      readonly stem: "better" | "equal" | "worse" | "unlike";
      readonly tail: "finished" | "capped" | "newBest" | "normal" | null;
      /** « Ton meilleur reste un essai modifié. » */
      readonly bestModified: boolean;
    };

export type ComparisonViewNote =
  | { readonly kind: "amrap"; readonly roundReps: number }
  | { readonly kind: "otherVersion"; readonly level: BenchmarkLevel }
  | { readonly kind: "normal"; readonly percent: number; readonly againstBest: boolean }
  | { readonly kind: "thisModified" };

export interface ComparisonView {
  readonly benchmarkKey: string;
  /** With `level`, "Fran · Rx". */
  readonly benchmarkName: string;
  readonly level: BenchmarkLevel;
  readonly partId: string;
  readonly isNewBest: boolean;
  readonly verdict: ComparisonViewVerdict;
  readonly rows: readonly ComparisonViewRow[];
  readonly notes: readonly ComparisonViewNote[];
}

/**
 * The card of `result`, an attempt of `benchmark`; the athlete's own attempts are in `all`, to tell which other versions
 * they have done. Whether an attempt is modified is derived from the athlete's current `loads`.
 */
export function comparisonViewOf(
  result: BenchmarkComparisonResult,
  all: readonly BenchmarkComparisonAttempt[],
  benchmark: Benchmark,
  loads: Sex | null,
  movements: Movements,
  words: ComparisonViewWords,
): ComparisonView {
  const { attempt, previous, best, vsPrevious, vsBest, isNewBest } = result;
  const part = attempt.part;
  const level = part.benchmarkVersion as BenchmarkLevel;
  const version = benchmarkVersion(benchmark, level);
  const capped = (vsPrevious?.capped ?? "none") !== "none" || (vsBest?.capped ?? "none") !== "none";
  const differencesOf = (of: SessionPart) => benchmarkPrescriptionDifferences(of, movements, version, loads);
  const thisModified = differencesOf(part).length > 0;

  const row = (
    label: ComparisonViewRow["label"],
    of: BenchmarkComparisonAttempt,
    difference: BenchmarkComparisonDifference | null,
    against: "previous" | "best" | null,
  ): ComparisonViewRow => {
    const differences = differencesOf(of.part);
    return {
      label,
      part: of.part,
      value: valueShown(of.part),
      date: dateOf(of.on, attempt.on),
      extra: extraOf(of.part, capped),
      modified: differences.length > 0,
      ...changesOf(of.part, movements, against === null ? [] : differences, version, words),
      chip: chipOf(difference),
      gap: gapOf(difference, against),
    };
  };

  const rows = [row("this", attempt, null, null)];
  if (previous) rows.push(row("previous", previous, vsPrevious, "previous"));
  if (best) rows.push(row(isNewBest ? "bestBefore" : "best", best, vsBest, "best"));

  const notes: ComparisonViewNote[] = [];
  let verdict: ComparisonViewVerdict;
  // Without a previous attempt, this one is the first of its version.
  if (vsPrevious === null) {
    verdict = { stem: "first" };
    const other = all
      .filter((a) => a.part.benchmarkKey === part.benchmarkKey && a.part.benchmarkVersion !== level)
      .reduce<BenchmarkComparisonAttempt | null>(
        (latest, a) => (latest === null || benchmarkComparisonAttemptOrder(a, latest) > 0 ? a : latest),
        null,
      );
    if (other) notes.push({ kind: "otherVersion", level: other.part.benchmarkVersion as BenchmarkLevel });
  } else {
    const { sign } = vsPrevious;
    verdict = {
      stem: vsPrevious.capped === "unlike" ? "unlike" : sign > 0 ? "better" : sign < 0 ? "worse" : "equal",
      tail:
        vsPrevious.capped === "other"
          ? "finished"
          : vsPrevious.capped === "this"
            ? "capped"
            : isNewBest
              ? "newBest"
              : vsPrevious.normal && sign !== 0
                ? "normal"
                : null,
      bestModified: !isNewBest && best !== null && differencesOf(best.part).length > 0,
    };
  }

  if (rows.some((r) => r.chip?.normal)) {
    const againstBest = isNewBest && vsBest?.normal === true;
    notes.push({ kind: "normal", percent: BENCHMARK_COMPARISON_NORMAL_VARIATION_PERCENT, againstBest });
  }

  const roundReps = part.type === "amrap" ? benchmarkComparisonRoundReps(part) : 0;
  if (roundReps > 0) notes.unshift({ kind: "amrap", roundReps });
  if (thisModified) notes.push({ kind: "thisModified" });

  return {
    benchmarkKey: benchmark.key,
    benchmarkName: benchmark.name,
    level,
    partId: part.id,
    isNewBest,
    verdict,
    rows,
    notes,
  };
}

const dateOf = (on: Day, of: Day) => frenchDay(on, on.slice(0, 4) === of.slice(0, 4) ? "d MMM" : "d MMM yyyy");

function valueShown(part: SessionPart): ComparisonViewValue {
  if (part.type !== "for_time" || part.timeSeconds !== null || part.timeCapSeconds === null) return { kind: "score" };
  const capSeconds = part.timeCapSeconds;
  const { repsMissing } = part;
  if (repsMissing !== null) {
    const counted = repsMissing === 1 ? "repMissing" : "repsMissing";
    return { kind: "capped", capSeconds, count: repsMissing, counted };
  }
  const counted = part.repsAtCap === 1 ? "repDone" : "repsDone";
  return { kind: "capped", capSeconds, count: part.repsAtCap ?? 0, counted };
}

function extraOf(part: SessionPart, capped: boolean): ComparisonViewExtra | null {
  if (part.type === "amrap" && benchmarkComparisonRoundReps(part) > 0) {
    return { kind: "totalReps", count: benchmarkComparisonTotalReps(part) };
  }
  return part.type === "for_time" && part.timeSeconds !== null && capped ? { kind: "finished" } : null;
}

function chipOf(difference: BenchmarkComparisonDifference | null): ComparisonViewChip | null {
  if (difference === null || difference.sign === 0 || difference.amount === null) return null;
  const { amount, percent, sign, normal } = difference;
  const one = Math.abs(amount) === 1;
  const units = {
    seconds: "seconds",
    repsMissing: one ? "repMissing" : "repsMissing",
    reps: one ? "rep" : "reps",
  } as const;
  return {
    better: sign > 0,
    amount: `${amount < 0 ? "−" : "+"}${Math.abs(amount)}`,
    unit: units[difference.unit],
    percent: percent === null ? null : signedPercent(percent),
    normal,
  };
}

function signedPercent(percent: Decimal): string {
  const below = percent.lessThan(0);
  return `${below ? "−" : "+"}${frenchNumber(below ? percent.times(-1) : percent, "0.0")}`;
}

function gapOf(
  difference: BenchmarkComparisonDifference | null,
  against: "previous" | "best" | null,
): ComparisonViewRow["gap"] {
  if (difference === null || difference.capped === "none" || against === null) return null;
  if (difference.capped === "unlike") return "unlike";
  return `${against}${difference.capped === "other" ? "Capped" : "Finished"}`;
}

/** The lines of a modified attempt that it changes, marked with what was prescribed. */
function changesOf(
  part: SessionPart,
  movements: Movements,
  differences: readonly PrescriptionDifference[],
  version: BenchmarkVersion,
  words: ComparisonViewWords,
): Pick<ComparisonViewRow, "changes" | "removed"> {
  const lines = sessionPartLines(part).filter((sets) => movements.has(sets[0].movementId));
  const changed = differences.filter((d) => d.line >= 0 && d.change !== "lineRemoved").map((d) => d.line);
  const changes = [...new Set(changed)]
    .sort((a, b) => a - b)
    .flatMap((at) => {
      const sets = lines[at];
      if (!sets) return [];
      const own = differences.filter((d) => d.line === at);
      const prescribed = version.lines[at] ?? null;
      return [partTextMarkedLine(words.line(part, sets), sets, movements, own, prescribed, words.quantity)];
    });
  const removed = differences.filter((d) => d.change === "lineRemoved").map((d) => d.movement ?? "");
  return { changes, removed };
}

// Pages/Sessions/BenchmarkPages.cs, `BenchmarkAttempt.Of`, and Detail.cshtml.cs, `Compare`.

/** The attempts of the athlete, every benchmark and version, oldest first. A plan is not an attempt. */
export const benchmarkAttemptOf = (sessions: readonly Session[]): readonly BenchmarkComparisonAttempt[] =>
  sessions
    .filter((s) => !s.isPlanned)
    .flatMap((s) =>
      s.parts
        .filter((p) => p.benchmarkKey !== null && p.benchmarkVersion !== null)
        .map((part) => ({ on: s.performedOn, at: s.performedAt, part })),
    )
    .sort(benchmarkComparisonAttemptOrder);

/**
 * The cards of the page of a session, one per part that is an attempt of a benchmark of the catalogue, in the order of
 * the parts. `sessions` are all of the athlete's.
 */
export function comparisonViewsOf(
  session: Session,
  sessions: readonly Session[],
  catalogue: BenchmarkCatalogue,
  loads: Sex | null,
  movements: Movements,
  words: ComparisonViewWords,
): readonly ComparisonView[] {
  const attempts = benchmarkAttemptOf(sessions);
  return session.parts
    .toSorted((a, b) => a.position - b.position)
    .flatMap((part) => {
      const benchmark = benchmarkCatalogueFind(catalogue, part.benchmarkKey);
      if (benchmark === null || part.benchmarkVersion === null || !benchmarkFits(benchmark, part)) return [];
      const attempt = attempts.find((a) => a.part.id === part.id);
      if (!attempt) return [];
      const result = benchmarkComparisonOf(attempt, attempts);
      return [comparisonViewOf(result, attempts, benchmark, loads, movements, words)];
    });
}
