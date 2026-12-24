import { catalogues } from "../../../catalogues";
import { Button } from "../../../components/Button";
import { Icon } from "../../../components/Icon";
import type { Rpe } from "../../../components/RpeChip";
import { rpeWords } from "../../../components/RpeChip";
import { TextArea } from "../../../components/TextArea";
import { SESSION_NOTES_MAX_LENGTH } from "../../../rules/session-rules";
import { stepsBenchmarkChanges } from "../../../rules/steps-benchmark";
import { type StepsStep, stepsFirstOf } from "../../../rules/steps-flow";
import { stepsIsScored } from "../../../rules/steps-rules";
import { stepsDaySaid, stepsScoreSaid } from "../../../rules/steps-text";
import { BenchmarkChanges } from "../BenchmarkChanges";
import { StepLink } from "../StepLink";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, useStep } from "../step";
import { PartEntry } from "./PartEntry";

/** All that was entered, each thing leading to its page, and the button that saves. */
export function SummaryStep() {
  const step = useStep();
  const { entry, ahead, performed, saving, source, change, go, save } = step;
  const data = { ...source, catalogue: catalogues.movements, benchmarks: catalogues.benchmarks };
  const { parts, rpe } = entry;
  // A run counts a rest down between two parts only.
  const passed = ahead && [parts.at(0), parts.at(-1)].some((part) => part?.type === "rest");
  const dateOnly = ahead || !parts.some(stepsIsScored);
  return (
    <StepPage
      title={texts("Steps.Summary.Title")}
      actions={
        <Button look="primary" icon="i-check" busy={saving} onClick={save}>
          {texts(ahead ? "Plan.Submit" : "New.Submit")}
        </Button>
      }
    >
      {ahead && <p className="muted">{texts("Field.ScoreLater")}</p>}
      <ul className="list">
        <Answer
          title={texts(dateOnly ? "Steps.Summary.Date" : "Steps.End.Title")}
          note={stepsDaySaid(performed)}
          step="end"
        />
      </ul>
      <ol className="stack-sm">
        {parts.map((part, p) => (
          <PartEntry
            // biome-ignore lint/suspicious/noArrayIndexKey: two parts may be the same.
            key={p}
            part={part}
            onOpen={() => go(stepsFirstOf(entry, p, "summary"))}
            changes={<BenchmarkChanges differences={stepsBenchmarkChanges(part, data)} />}
            end={
              <span className="row-end session-head-chev num">
                <strong>{!ahead && stepsIsScored(part) && stepsScoreSaid(part, words)}</strong>
                <Icon name="i-chevron" />
              </span>
            }
          />
        ))}
      </ol>
      {passed && <p className="hint">{texts("Steps.Summary.Rest")}</p>}
      {!ahead && (
        <ul className="list">
          <Answer
            title={texts("Steps.Summary.Rpe")}
            note={rpe === null ? texts("Steps.Rpe.None") : rpeWords(rpe as Rpe)}
            {...(rpe !== null && { end: String(rpe) })}
            step="rpe"
          />
        </ul>
      )}
      <TextArea
        label={texts("Field.Notes")}
        optional
        rows={2}
        maxLength={SESSION_NOTES_MAX_LENGTH}
        value={entry.notes}
        onChange={(notes) => change((now) => ({ ...now, notes }))}
        error={errorOf(step, "notes")}
      />
    </StepPage>
  );
}

/** An answer that is not of a part, and the page that asks it. */
function Answer({ title, note, end, step: to }: { title: string; note: string; end?: string; step: StepsStep }) {
  const { go } = useStep();
  return (
    <li>
      <StepLink
        className="row"
        onOpen={() => {
          go({ step: to, part: 0, from: "summary" });
        }}
      >
        <span className="row-main">
          <span className="row-title">{title}</span>
          <br />
          <span className="muted small num">{note}</span>
        </span>
        {end && (
          <span className="row-end num">
            <strong>{end}</strong>
          </span>
        )}
        <Icon name="i-chevron" />
      </StepLink>
    </li>
  );
}
