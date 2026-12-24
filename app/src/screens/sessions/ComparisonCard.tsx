import { useId } from "react";
import { ChangedValue } from "../../components/ChangedValue";
import { Delta } from "../../components/Delta";
import { LinkButton } from "../../components/LinkButton";
import { Tag } from "../../components/Tag";
import type {
  ComparisonView,
  ComparisonViewChip,
  ComparisonViewNote,
  ComparisonViewRow,
} from "../../rules/comparison-view";
import { partTextDuration } from "../../rules/part-text";
import { partTexts, trainingTexts } from "../../texts/texts";
import { MarkedLine } from "./MarkedLine";
import { sessionTexts } from "./words";

const LABELS = { this: "Cmp.This", previous: "Cmp.Previous", best: "Cmp.Best", bestBefore: "Cmp.BestBefore" } as const;

const GAPS = {
  unlike: "Cmp.Gap.Unlike",
  previousCapped: "Cmp.Gap.Previous.Capped",
  previousFinished: "Cmp.Gap.Previous.Finished",
  bestCapped: "Cmp.Gap.Best.Capped",
  bestFinished: "Cmp.Gap.Best.Finished",
} as const;

const COUNTED = {
  repMissing: "Cmp.Missing.One",
  repsMissing: "Cmp.Missing.Other",
  repDone: "Cmp.Done.One",
  repsDone: "Cmp.Done.Other",
} as const;

const UNITS = {
  seconds: "Cmp.Unit.Seconds",
  rep: "Cmp.Unit.Rep",
  reps: "Cmp.Unit.Reps",
  repMissing: "Cmp.Unit.RepMissing",
  repsMissing: "Cmp.Unit.RepsMissing",
} as const;

const STEMS = {
  better: "Cmp.Verdict.Better",
  equal: "Cmp.Verdict.Equal",
  worse: "Cmp.Verdict.Worse",
  unlike: "Cmp.Verdict.Unlike",
} as const;

export interface ComparisonCardProps {
  view: ComparisonView;
  /** The session has other attempts: the title says which one it is. */
  several: boolean;
}

/** An attempt of a benchmark against the ones before: _Comparison.cshtml. */
export function ComparisonCard({ view, several }: ComparisonCardProps) {
  const id = useId();
  const name = partTexts("Benchmark.Name", view.benchmarkName, partTexts(`Benchmark.Level.${view.level}`));
  return (
    <section className="card stack-sm" aria-labelledby={id}>
      <h2 id={id}>{several ? sessionTexts("Cmp.Title.Of", name) : sessionTexts("Cmp.Title")}</h2>
      <p>
        <strong>{verdictOf(view, name)}</strong>
      </p>
      {view.isNewBest && (
        <p>
          <span className="tag tag-pr">{sessionTexts("Cmp.NewBest")}</span>
        </p>
      )}
      {view.rows.map((row) => (
        <Result key={row.label} row={row} />
      ))}
      {view.notes.map((note) => (
        <p key={note.kind} className="muted small">
          {noteOf(note, view.benchmarkName)}
        </p>
      ))}
      <LinkButton icon="i-list" href={`#/sessions/benchmarks/${view.benchmarkKey}/history`}>
        {sessionTexts("Cmp.History")}
      </LinkButton>
    </section>
  );
}

function Result({
  row: { label, value, date, extra, modified, changes, removed, chip, gap },
}: {
  row: ComparisonViewRow;
}) {
  const beside =
    extra === null
      ? date
      : `${date} · ${
          extra.kind === "finished"
            ? sessionTexts("Cmp.Finished")
            : partTexts(extra.count === 1 ? "Score.Reps.One" : "Score.Reps.Other", String(extra.count))
        }`;
  return (
    <div className="stack-sm">
      <p className="eyebrow">{sessionTexts(LABELS[label])}</p>
      <p>
        <span className="num">{shownValue(value)}</span> <span className="muted small">{beside}</span>
        {modified && (
          <>
            {" "}
            <Tag look="modified">{trainingTexts("Modified")}</Tag>
          </>
        )}
      </p>
      {changes.map((line, at) => (
        // biome-ignore lint/suspicious/noArrayIndexKey: two lines may be the same.
        <p key={at}>
          <span className="small">
            <MarkedLine line={line} />
          </span>
        </p>
      ))}
      {removed.map((movement) => (
        <p key={movement}>
          <span className="small">
            <ChangedValue was={sessionTexts("Was.One", movement)} />
          </span>
        </p>
      ))}
      {chip && (
        <p>
          <Delta better={chip.better}>{chipOf(chip)}</Delta>
          {chip.normal && (
            <>
              {" "}
              <Tag>{sessionTexts("Cmp.Normal.Tag")}</Tag>
            </>
          )}
        </p>
      )}
      {gap && (
        <p>
          <span className="small">{sessionTexts(GAPS[gap])}</span>
        </p>
      )}
    </div>
  );
}

const shownValue = (value: ComparisonViewRow["value"]) =>
  value.kind === "score"
    ? value.score
    : sessionTexts(
        "Cmp.Capped",
        partTextDuration(value.capSeconds),
        sessionTexts(COUNTED[value.counted], String(value.count)),
      );

const chipOf = ({ amount, unit, percent }: ComparisonViewChip) =>
  `${amount} ${sessionTexts(UNITS[unit])}${percent === null ? "" : ` · ${percent} %`}`;

function verdictOf({ verdict }: ComparisonView, name: string): string {
  if (verdict.stem === "first") return sessionTexts("Cmp.Verdict.First", name);
  const tails = {
    finished: () => sessionTexts("Cmp.Verdict.Finished"),
    capped: () => sessionTexts("Cmp.Verdict.Capped"),
    newBest: () => sessionTexts("Cmp.Verdict.NewBest", name),
    normal: () => sessionTexts("Cmp.Verdict.Normal"),
  };
  const tail = verdict.tail === null ? "" : tails[verdict.tail]();
  const modified = verdict.bestModified ? ` ${sessionTexts("Cmp.Verdict.BestModified")}` : "";
  return `${sessionTexts(STEMS[verdict.stem])}${tail}.${modified}`;
}

function noteOf(note: ComparisonViewNote, benchmark: string): string {
  switch (note.kind) {
    case "amrap":
      return sessionTexts("Cmp.Amrap", benchmark, String(note.roundReps));
    case "otherVersion":
      return sessionTexts("Cmp.OtherVersion", partTexts(`Benchmark.Level.${note.level}`));
    case "normal": {
      const normal = sessionTexts("Cmp.Normal", String(note.percent));
      return note.againstBest ? `${normal} ${sessionTexts("Cmp.Normal.Best")}` : normal;
    }
    case "thisModified":
      return sessionTexts("Cmp.ThisModified");
  }
}
