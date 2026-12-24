import { Fragment, type ReactNode } from "react";
import { Alert } from "../../components/Alert";
import { ChangedValue } from "../../components/ChangedValue";
import { LiftHead } from "../../components/LiftHead";
import { MovementLine } from "../../components/MovementLine";
import { PartHeading } from "../../components/PartHeading";
import { type SetLine, SetLines } from "../../components/SetLines";
import { SetTag } from "../../components/SetTag";
import type { Movements } from "../../rules/movement";
import { partTextBenchmarkName, partTextBenchmarkOf, partTextIntervals, partTextTitle } from "../../rules/part-text";
import { partTextWords } from "../../rules/part-text-differences";
import type { SessionPart } from "../../rules/session";
import {
  type SessionPartGroup,
  type SessionPartLine,
  type SessionPartSet,
  sessionPartViewOf,
} from "../../rules/session-part-view";
import { type SessionRow, sessionRowDifferencesOf } from "../../rules/session-rows";
import { partTexts } from "../../texts/texts";
import { MarkedLine } from "./MarkedLine";
import { maxShown, partWords, pillOf, sessionTexts } from "./words";

const DIFFERENCES = {
  duration: "Diff.Duration",
  timeCap: "Diff.TimeCap",
  intervalSeconds: "Diff.IntervalSeconds",
  intervalCount: "Diff.IntervalCount",
  times: "Diff.Times",
  movement: "Diff.Movement",
  sets: "Diff.Sets",
  reps: "Diff.Reps",
  load: "Diff.Load",
  quantity: "Diff.Quantity",
  added: "Diff.Added",
  removed: "Diff.Removed",
} as const;

export interface PartContentProps {
  part: SessionPart;
  row: SessionRow;
  movements: Movements;
  /** What can be done with the part, under its lines. */
  children?: ReactNode;
}

/** A part on the page of its session: _CardPart.cshtml. */
export function PartContent({ part, row, movements, children }: PartContentProps) {
  const title = partTextTitle(partWords, part);
  const differences = sessionRowDifferencesOf(row, part);
  const { lifts, written, groups, removed } = sessionPartViewOf(
    partWords,
    part,
    movements,
    row.maxes,
    row.prSets,
    differences,
  );
  const intervals = partTextIntervals(part);
  const attempt = partTextBenchmarkOf(partWords, part);
  const note = part.type === "strength" ? part.note : null;
  return (
    <section className="card stack-sm" aria-label={title}>
      <PartHeading>{title}</PartHeading>
      {intervals && (
        <p className="muted num">
          {partTexts("Fact.Intervals.Value", String(intervals.count), String(intervals.seconds))}
        </p>
      )}
      {differences && differences.length > 0 && attempt && (
        <Alert
          kind="warn"
          icon="i-edit"
          role="note"
          title={sessionTexts("Modified.Title", partTextBenchmarkName(partWords, attempt.benchmark, attempt.version))}
        >
          <p>
            {differences
              .map(partTextWords)
              .map(({ key, movement }) => sessionTexts(DIFFERENCES[key], ...(movement === null ? [] : [movement])))
              .join(" ")}
          </p>
        </Alert>
      )}
      {lifts.map(({ liftId, name, max, sets }) => (
        <Fragment key={liftId}>
          <LiftHead lift={name} {...(max && maxShown(max))} />
          <SetLines sets={sets.map(setLine)} />
        </Fragment>
      ))}
      {written.length > 0 && (
        <ul className="movement-lines">
          <Written lines={written} />
        </ul>
      )}
      {groups.map((group, at) => (
        <Group
          // biome-ignore lint/suspicious/noArrayIndexKey: two blocks may have the same heading.
          key={at}
          group={group}
        >
          {at === groups.length - 1 &&
            removed.map((movement) => (
              <li key={movement}>
                <ChangedValue was={sessionTexts("Was.One", movement)} />
              </li>
            ))}
        </Group>
      ))}
      {children}
      {note !== null && <p className="muted prewrap">{sessionTexts("Detail.PartNote", note)}</p>}
    </section>
  );
}

function Group({ group: { heading, written, lines }, children }: { group: SessionPartGroup; children: ReactNode }) {
  return (
    <>
      {heading !== null && <h3 className="label">{heading}</h3>}
      <ul className="movement-lines">
        <Written lines={written} />
        {lines.map((line, at) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: a movement may come twice.
          <Line key={at} line={line} />
        ))}
        {children}
      </ul>
    </>
  );
}

const Written = ({ lines }: { lines: readonly string[] }) =>
  lines.map((line, at) => (
    // biome-ignore lint/suspicious/noArrayIndexKey: two lines may be the same.
    <li key={at} className="wod-line">
      {line}
    </li>
  ));

function Line({ line: { movement, line, isPr, efforts } }: { line: SessionPartLine }) {
  const [only, ...others] = efforts?.sets ?? [];
  const several = others.length > 0;
  const content = (
    <>
      <MarkedLine line={line} />
      {/* With several efforts, the tag is on the set that made the record. */}
      {!several && (only ? only.isPr : isPr) && <Tagged is="pr" />}
    </>
  );
  if (!efforts || !only?.effort) return <MovementLine movement={movement}>{content}</MovementLine>;
  const max = maxShown(efforts.max);
  return (
    <MovementLine
      movement={movement}
      effort={several ? { max, sets: efforts.sets.map(setLine) } : { max, pill: pillOf(only.effort) }}
    >
      {content}
    </MovementLine>
  );
}

const Tagged = ({ is }: { is: "pr" | "failed" }) => (
  <>
    {" "}
    <SetTag is={is} />
  </>
);

const setLine = ({ text, isPr, failed, effort }: SessionPartSet, at: number): SetLine => ({
  id: String(at),
  text: (
    <>
      {text}
      {isPr && <Tagged is="pr" />}
      {failed && <Tagged is="failed" />}
    </>
  ),
  ...(effort && { effort: pillOf(effort) }),
});
