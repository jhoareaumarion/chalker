import { benchmarkCatalogueFind } from "../../src/rules/benchmark-catalogue";
import {
  type BenchmarkComparisonAttempt,
  type BenchmarkComparisonDifference,
  benchmarkComparisonOf,
} from "../../src/rules/benchmark-comparison";
import {
  type ComparisonView,
  type ComparisonViewNote,
  type ComparisonViewRow,
  comparisonViewOf,
} from "../../src/rules/comparison-view";
import type { Sex } from "../../src/rules/sex";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movements } from "../comparison/made-up";
import { markedHtml, quantityText } from "./part-text-written";

// The rule returns what the card says; here it is written as the subject writes the site's card, each text by its key.

interface Input {
  attempts: readonly BenchmarkComparisonAttempt[];
  of: number;
  loads: Sex | null;
  lines: readonly (readonly string[])[];
  scores: readonly (string | null)[];
  vsPrevious: BenchmarkComparisonDifference | null;
}

compare("comparison-views", ({ attempts, of, loads, lines, scores, vsPrevious }: Input) => {
  const attempt = attempts[of] as BenchmarkComparisonAttempt;
  const result = benchmarkComparisonOf(attempt, attempts);
  const benchmark = benchmarkCatalogueFind(benchmarkCatalogue, attempt.part.benchmarkKey);
  if (!benchmark) throw new Error("No benchmark");
  const index = (partId: string) => attempts.findIndex((a) => a.part.id === partId);
  const view = comparisonViewOf(
    vsPrevious ? { ...result, vsPrevious } : result,
    attempts,
    benchmark,
    loads,
    movements,
    {
      line: (part, sets) => lines[index(part.id)]?.[sets[0].position] ?? "",
      quantity: quantityText,
    },
  );
  return written(view, (row) => scores[index(row.part.id)] ?? "");
});

const nameOf = (view: ComparisonView) => `Benchmark.Name(${view.benchmarkName}|Benchmark.Level.${view.level})`;

const capitalized = (text: string) => text.charAt(0).toUpperCase() + text.slice(1);

const LABELS = { this: "This", previous: "Previous", best: "Best", bestBefore: "BestBefore" } as const;

const GAPS = {
  unlike: "Unlike",
  previousCapped: "Previous.Capped",
  previousFinished: "Previous.Finished",
  bestCapped: "Best.Capped",
  bestFinished: "Best.Finished",
} as const;

const COUNTED = {
  repMissing: "Cmp.Missing.One",
  repsMissing: "Cmp.Missing.Other",
  repDone: "Cmp.Done.One",
  repsDone: "Cmp.Done.Other",
} as const;

function written(view: ComparisonView, score: (row: ComparisonViewRow) => string) {
  const name = nameOf(view);
  return {
    verdict: verdict(view, name),
    isNewBest: view.isNewBest,
    rows: view.rows.map((row) => ({
      label: `Cmp.${LABELS[row.label]}`,
      value: value(row, score),
      date: row.date,
      extra:
        row.extra === null
          ? null
          : row.extra.kind === "finished"
            ? "Cmp.Finished"
            : `Score.Reps.${row.extra.count === 1 ? "One" : "Other"}(${row.extra.count})`,
      modified: row.modified,
      changes: [...row.changes.map(markedHtml), ...row.removed.map((m) => `<span class="was">Was.One(${m})</span>`)],
      chip: row.chip && {
        better: row.chip.better,
        text:
          `${row.chip.amount} Cmp.Unit.${capitalized(row.chip.unit)}` +
          (row.chip.percent === null ? "" : ` · ${row.chip.percent} %`),
        normal: row.chip.normal,
      },
      gap: row.gap && `Cmp.Gap.${GAPS[row.gap]}`,
    })),
    notes: view.notes.map((note) => noteText(note, view.benchmarkName)),
    name,
    partId: view.partId,
  };
}

function noteText(note: ComparisonViewNote, benchmark: string): string {
  switch (note.kind) {
    case "amrap":
      return `Cmp.Amrap(${benchmark}|${note.roundReps})`;
    case "otherVersion":
      return `Cmp.OtherVersion(Benchmark.Level.${note.level})`;
    case "normal":
      return `Cmp.Normal(${note.percent})${note.againstBest ? " Cmp.Normal.Best" : ""}`;
    case "thisModified":
      return "Cmp.ThisModified";
  }
}

function value(row: ComparisonViewRow, score: (row: ComparisonViewRow) => string): string {
  if (row.value.kind === "score") return score(row);
  const { capSeconds, count, counted } = row.value;
  const cap = `${Math.floor(capSeconds / 60)}:${String(capSeconds % 60).padStart(2, "0")}`;
  return `Cmp.Capped(${cap}|${COUNTED[counted]}(${count}))`;
}

function verdict({ verdict }: ComparisonView, name: string): string {
  if (verdict.stem === "first") return `Cmp.Verdict.First(${name})`;
  const tails = {
    finished: "Cmp.Verdict.Finished",
    capped: "Cmp.Verdict.Capped",
    newBest: `Cmp.Verdict.NewBest(${name})`,
    normal: "Cmp.Verdict.Normal",
  };
  const tail = verdict.tail === null ? "" : tails[verdict.tail];
  const modified = verdict.bestModified ? " Cmp.Verdict.BestModified" : "";
  return `Cmp.Verdict.${capitalized(verdict.stem)}${tail}.${modified}`;
}
