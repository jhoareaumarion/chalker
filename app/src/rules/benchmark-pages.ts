import {
  type Benchmark,
  type BenchmarkCatalogue,
  type BenchmarkLevel,
  type BenchmarkLine,
  type BenchmarkVersion,
  benchmarkLoadFor,
  benchmarkVersion,
} from "./benchmark-catalogue";
import { BENCHMARK_CATALOGUE_LEVELS, benchmarkCatalogueLevelFromCode } from "./benchmark-catalogue-rules";
import { type BenchmarkComparisonAttempt, benchmarkComparisonBest } from "./benchmark-comparison";
import { addDays, type Day } from "./days";
import { frenchDay } from "./french";
import type { MovementChoices } from "./movement-choices";
import { movementChoicesSearchKey } from "./movement-choices";
import type { Movements } from "./movement";
import { type PartText, partTextQuantityText, partTextScore } from "./part-text";
import {
  amrapPartHasBuyIn,
  emomPartInTurn,
  type PartType,
  type Session,
  type SessionPart,
} from "./session";
import { partFormForBenchmark, partFormToFields } from "./session-form";
import { sessionInputValidate } from "./session-input";
import { sessionCreate } from "./session-rules";
import type { SessionRow } from "./session-rows";
import { type StepsPart, type StepsSource, sessionStepsOf } from "./session-steps";
import type { Sex } from "./sex";
import { trim } from "./strings";

// Pages/Sessions/BenchmarkPages.cs, Benchmarks.cshtml.cs, BenchmarkVersions.cshtml.cs, MarkBenchmark.cshtml.cs,
// BenchmarkHistory.cshtml.cs and FilledFormModel.cs: what the pages of a benchmark show, and what they start.

/** The texts of the site that say a benchmark in short. */
export type BenchmarkTextKey = "Bench.Min" | "Bench.Sec" | "Bench.Cap" | "Bench.Amrap" | "Bench.Emom";

export type BenchmarkWords = (key: BenchmarkTextKey, ...slots: string[]) => string;

/**
 * "21-15-9 Thruster 43 kg, Pull-up": consecutive lines with the same several sets share their scheme; a line with one set
 * starts with its reps; a line without reps ends with its quantity. Groups with different schemes are told apart by a
 * semicolon. `loads` null leaves the loads out.
 */
export function benchmarkTextLines(version: BenchmarkVersion, loads: Sex | null): string {
  const groups: { readonly scheme: string; readonly names: string[] }[] = [];
  for (const line of version.lines) {
    const scheme = line.reps.some((r) => r === null) ? "" : line.reps.join("-");
    const sets = scheme === "" && line.reps.length > 1 ? ` ×${line.reps.length}` : "";
    const name = `${line.movement}${quantityOf(line, loads)}${sets}`;
    const last = groups.at(-1);
    if (scheme.includes("-") && last?.scheme === scheme) last.names.push(name);
    else groups.push({ scheme, names: [name] });
  }
  const several = groups.some((g) => g.scheme.includes("-"));
  return groups
    .map((g) => `${g.scheme === "" ? "" : `${g.scheme} `}${g.names.join(", ")}`)
    .join(several ? "; " : ", ");
}

function quantityOf(line: BenchmarkLine, loads: Sex | null): string {
  if (line.load) return loads ? ` ${partTextQuantityText(benchmarkLoadFor(line.load, loads), "kg")}` : "";
  const [first] = line.quantities;
  return first ? ` ${partTextQuantityText(first.value, first.unit)}` : "";
}

const duration = (words: BenchmarkWords, seconds: number) =>
  seconds % 60 === 0 ? words("Bench.Min", String(seconds / 60)) : words("Bench.Sec", String(seconds));

/**
 * The benchmark in one line: "21-15-9 Thruster, Pull-up · cap 12 min", "20 min : 5 Pull-up, ...",
 * "30 × 1 min : 5 Pull-up, ...".
 */
export function benchmarkTextSummary(
  benchmark: Benchmark,
  version: BenchmarkVersion,
  loads: Sex | null,
  words: BenchmarkWords,
): string {
  const lines = benchmarkTextLines(version, loads);
  switch (benchmark.type) {
    case "amrap":
      return words("Bench.Amrap", duration(words, version.durationSeconds as number)) + lines;
    case "emom": {
      const every = duration(words, version.intervalSeconds as number);
      return words("Bench.Emom", String(version.intervalCount), every) + lines;
    }
    default:
      return version.timeCapSeconds === null
        ? lines
        : `${lines} · ${words("Bench.Cap", duration(words, version.timeCapSeconds))}`;
  }
}

/** The longest text the catalogue is filtered by. */
export const BENCHMARK_FILTER_MAX_LENGTH = 60;

export interface BenchmarkRow {
  readonly key: string;
  readonly name: string;
  readonly summary: string;
  /** The athlete's latest result, "4:31 · Rx"; null without one. */
  readonly latest: string | null;
  /** What a filter is looked for in: its name and the movements of its Rx version. */
  readonly search: string;
}

const GROUPS: readonly PartType[] = ["for_time", "amrap", "emom"];

/** Whether a row is kept by what is typed: case, accents, spaces and hyphens ignored. */
export const benchmarkRowMatches = (row: BenchmarkRow, typed: string) =>
  row.search.includes(movementChoicesSearchKey(trim(typed).slice(0, BENCHMARK_FILTER_MAX_LENGTH)));

/** The catalogue by type, For Time, AMRAP then EMOM, with the latest of `attempts`, which are oldest first. */
export function benchmarkGroupsOf(
  catalogue: BenchmarkCatalogue,
  attempts: readonly BenchmarkComparisonAttempt[],
  movements: Movements,
  text: PartText,
  words: BenchmarkWords,
): readonly { readonly type: PartType; readonly rows: readonly BenchmarkRow[] }[] {
  const latest = new Map(attempts.map((a) => [a.part.benchmarkKey, a]));
  const rows = catalogue.all.map((benchmark) => {
    const rx = benchmarkVersion(benchmark, "rx");
    const last = latest.get(benchmark.key);
    const score = last ? partTextScore(text, last.part, movements) : null;
    return {
      type: benchmark.type,
      row: {
        key: benchmark.key,
        name: benchmark.name,
        summary: benchmarkTextSummary(benchmark, rx, null, words),
        latest:
          score === null || !last?.part.benchmarkVersion
            ? null
            : `${score} · ${text.text(`Benchmark.Level.${last.part.benchmarkVersion}`)}`,
        search: movementChoicesSearchKey(`${benchmark.name} ${rx.lines.map((l) => l.movement).join(" ")}`),
      },
    };
  });
  return GROUPS.map((type) => ({ type, rows: rows.filter((r) => r.type === type).map((r) => r.row) }));
}

/** One version as its card shows it: its text without loads and with each column's. */
export interface BenchmarkCard {
  readonly level: BenchmarkLevel;
  readonly plain: string;
  readonly men: string;
  readonly women: string;
  /** The athlete's best result of it: "4:31" on "3 déc."; null when not done yet. */
  readonly best: { readonly score: string; readonly date: string } | null;
}

export interface BenchmarkVersions {
  /** The version checked: the one asked for, else the last one done, else Rx. */
  readonly selected: BenchmarkLevel;
  readonly cards: readonly BenchmarkCard[];
  /** "cap 12 min", "20 min", "30 × 1 min", or "" for a For Time without a cap. */
  readonly meta: string;
}

/** `attempts` are the athlete's, oldest first, of any benchmark; `asked` the code of a version, if the address has one. */
export function benchmarkVersionsOf(
  benchmark: Benchmark,
  asked: string | null,
  attempts: readonly BenchmarkComparisonAttempt[],
  movements: Movements,
  text: PartText,
  words: BenchmarkWords,
): BenchmarkVersions {
  const own = attempts.filter((a) => a.part.benchmarkKey === benchmark.key);
  const scored = own.filter((a) => partTextScore(text, a.part, movements) !== null);
  const cards = BENCHMARK_CATALOGUE_LEVELS.map(({ level }) => {
    const version = benchmarkVersion(benchmark, level);
    const best = benchmarkComparisonBest(scored.filter((a) => a.part.benchmarkVersion === level));
    return {
      level,
      plain: benchmarkTextLines(version, null),
      men: benchmarkTextLines(version, "men"),
      women: benchmarkTextLines(version, "women"),
      best: best && { score: partTextScore(text, best.part, movements) ?? "", date: frenchDay(best.on, "d MMM") },
    };
  });
  const rx = benchmarkVersion(benchmark, "rx");
  const meta =
    benchmark.type === "amrap"
      ? duration(words, rx.durationSeconds as number)
      : benchmark.type === "emom"
        ? `${rx.intervalCount} × ${duration(words, rx.intervalSeconds as number)}`
        : rx.timeCapSeconds === null
          ? ""
          : words("Bench.Cap", duration(words, rx.timeCapSeconds));
  return {
    selected: benchmarkCatalogueLevelFromCode(asked) ?? own.at(-1)?.part.benchmarkVersion ?? "rx",
    cards,
    meta,
  };
}

/**
 * A version as the entry of a new session holds it, its result left to enter: as a plan of it would be saved, which has no
 * score, then as the steps hold a saved part. Null when a rule refuses it. `now` is the instant, `localNow` the same one
 * in the time zone of the phone: "2026-12-24T18:30:00".
 */
export function benchmarkStepsOf(
  benchmark: Benchmark,
  level: BenchmarkLevel,
  loads: Sex,
  choices: MovementChoices,
  source: StepsSource,
  benchmarks: BenchmarkCatalogue,
  now: string,
  localNow: string,
  newId: () => string,
): readonly StepsPart[] | null {
  const form = partFormForBenchmark(benchmark, benchmarkVersion(benchmark, level), loads, choices);
  const tomorrow = `${addDays(localNow.slice(0, 10) as Day, 1)}${localNow.slice(10)}`;
  const { value } = sessionInputValidate(
    tomorrow,
    null,
    [partFormToFields(form, choices)],
    localNow,
    true,
    true,
    benchmarks,
    newId,
  );
  return value && sessionStepsOf(sessionCreate(value, now, newId), source);
}

/** Whether a part of a done session can be marked: an AMRAP, For Time or EMOM that could be an attempt of a benchmark. */
export function benchmarkCanMark(part: SessionPart): boolean {
  switch (part.type) {
    case "amrap":
      return !amrapPartHasBuyIn(part);
    case "for_time":
      return part.blockRounds === null;
    case "emom":
      return !emomPartInTurn(part);
    default:
      return false;
  }
}

/** The benchmarks a part can be marked as, those of its type, each with its Rx version in short. */
export const benchmarkMarkChoices = (catalogue: BenchmarkCatalogue, type: PartType, words: BenchmarkWords) =>
  catalogue.all
    .filter((benchmark) => benchmark.type === type)
    .map((benchmark) => ({
      key: benchmark.key,
      name: benchmark.name,
      summary: benchmarkTextSummary(benchmark, benchmarkVersion(benchmark, "rx"), null, words),
    }));

/** The sessions that « Précédents résultats » shows: the done ones with a part marked with this benchmark. */
export const benchmarkHistoryOf = (sessions: readonly Session[], key: string): readonly Session[] =>
  sessions.filter((s) => !s.isPlanned && s.parts.some((p) => p.benchmarkKey === key));

/** The card of one of them, which draws that benchmark's parts only: the others are on the session's page. */
export function benchmarkHistoryRow(row: SessionRow, key: string): SessionRow {
  const parts = row.parts.filter((p) => p.benchmarkKey === key);
  const differences = Object.fromEntries(
    Object.entries(row.differences).filter(([id]) => parts.some((p) => p.id === id)),
  );
  return { ...row, parts, differences };
}
