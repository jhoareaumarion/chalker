import { useId } from "react";
import { catalogues } from "../../catalogues";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { ErrorMessage } from "../../components/ErrorMessage";
import { Icon } from "../../components/Icon";
import { PartCard } from "../../components/PartCard";
import { type Rpe, rpeWords } from "../../components/RpeChip";
import { Tag } from "../../components/Tag";
import { TextArea } from "../../components/TextArea";
import { BACK } from "../../navigation";
import { forceKilos } from "../../rules/force-typing";

import { SESSION_INPUT_MAX_PARTS } from "../../rules/session-input";
import { SESSION_NOTES_MAX_LENGTH } from "../../rules/session-rules";
import type { StepsSetLine } from "../../rules/session-steps";
import { stepsBenchmarkChanges, stepsBenchmarkSavedChanges } from "../../rules/steps-benchmark";
import { type StepsCorrected, stepsCorrectionIsRescored, stepsCorrectionIsReshaped } from "../../rules/steps-correct";
import { stepsSoleStep, stepsWithPartMoved } from "../../rules/steps-flow";
import { stepsIsScored, stepsTopLoad } from "../../rules/steps-rules";
import { stepsDaySaid, stepsScoreSaid, stepsTitleOf } from "../../rules/steps-text";
import { trainingTexts } from "../../texts/texts";
import { BenchmarkChanges } from "../entry/BenchmarkChanges";
import { StepLink } from "../entry/StepLink";
import { texts, words } from "../entry/source";
import { movesOf } from "../entry/steps/LineItem";
import { useMenuFocus } from "../entry/steps/useMenuFocus";
import { CardBody } from "./CardBody";
import type { Correction } from "./Correct";
import { correctTexts } from "./words";

/** The session being corrected: its date and scores, its parts, its notes, then « Enregistrer » (ADR 0054). */
export function CorrectEdit({ correction }: { correction: Correction }) {
  const {
    entry,
    session,
    source,
    heading,
    performed,
    planned,
    validating,
    saving,
    error,
    change,
    fail,
    go,
    save,
    toScore,
  } = correction;
  const parts = entry.parts as readonly StepsCorrected[];
  const { list, add, focusMenu } = useMenuFocus<HTMLDivElement>();
  const errorId = useId();
  const durations = !correction.session.isPlanned;
  const scored = !planned && parts.some(stepsIsScored);
  const title = planned
    ? correctTexts("Steps.Summary.Date")
    : scored
      ? correctTexts(durations ? "Edit.Results.Duration" : "Edit.Results")
      : correctTexts(durations ? "Edit.Results.Duration.NoScore" : "Edit.Results.NoScore");
  const move = (p: number, by: -1 | 1) => {
    fail(null);
    change((now) => stepsWithPartMoved(now, p, by));
    focusMenu(p + by);
  };
  const removePart = (p: number) => {
    fail(null);
    change((now) => ({ ...now, parts: now.parts.toSpliced(p, 1) }));
    focusMenu(Math.min(p, parts.length - 2));
  };
  const data = { ...source, catalogue: catalogues.movements, benchmarks: catalogues.benchmarks };
  // A part that is not reshaped is saved as it was read.
  const changesOf = (part: StepsCorrected, reshaped: boolean) => {
    const read = session.parts.find(({ id }) => id === part.origin?.id);
    return read && !reshaped ? stepsBenchmarkSavedChanges(read, data) : stepsBenchmarkChanges(part, data);
  };
  const wrong = error?.field === "parts" ? error.message : undefined;
  return (
    <form
      className="stack"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        if (validating) toScore();
        else save();
      }}
    >
      <BackTitle href={BACK} backName={correctTexts("Edit.Back.Session")} title={heading} />
      {!validating && (
        <ul className="list">
          <li>
            <StepLink className="row" onOpen={() => go({ step: "end", part: 0 })}>
              <span className="row-main">
                <span className="row-title">{title}</span>
                <br />
                <span className="muted small num">{stepsDaySaid(performed)}</span>
              </span>
              <Icon name="i-edit" />
            </StepLink>
          </li>
        </ul>
      )}
      {!planned && !validating && <ScoreSummary parts={parts} rpe={entry.rpe} />}
      <div className="stack" ref={list}>
        {parts.map((part, p) => {
          const name = stepsTitleOf(part, words);
          const reshaped = stepsCorrectionIsReshaped(part);
          return (
            <PartCard
              // biome-ignore lint/suspicious/noArrayIndexKey: two parts may be the same, and a card holds no state.
              key={p}
              title={name}
              tag={reshaped && <ModifiedTag />}
              edit={{
                name: correctTexts("Edit.Part", name),
                onOpen: () => go({ step: stepsSoleStep(part) ?? "part", part: p }),
              }}
              menu={{
                name: texts("Movements.Actions", name),
                actions: movesOf(
                  p,
                  parts.length,
                  (by) => move(p, by),
                  () => removePart(p),
                ),
              }}
            >
              <BenchmarkChanges differences={changesOf(part, reshaped)} tagged={reshaped} />
              <CardBody part={part} />
            </PartCard>
          );
        })}
      </div>
      <div className="stack-sm">
        <Button
          ref={add}
          block
          icon="i-plus"
          disabled={parts.length >= SESSION_INPUT_MAX_PARTS}
          onClick={() => go({ step: "type", part: parts.length })}
        >
          {correctTexts("Add.Title")}
        </Button>
        {wrong && (
          <div role="alert">
            <ErrorMessage id={errorId}>{wrong}</ErrorMessage>
          </div>
        )}
      </div>
      <TextArea
        label={texts("Field.Notes")}
        optional
        rows={2}
        maxLength={SESSION_NOTES_MAX_LENGTH}
        value={entry.notes}
        onChange={(notes) => change((now) => ({ ...now, notes }))}
        error={error?.field === "notes" ? error.message : undefined}
      />
      <ActionBar>
        {validating ? (
          <Button type="submit" look="primary">
            {texts("Steps.Continue")}
          </Button>
        ) : (
          <Button type="submit" look="primary" icon="i-check" busy={saving}>
            {correctTexts("Edit.Save")}
          </Button>
        )}
      </ActionBar>
    </form>
  );
}

const ModifiedTag = () => <Tag look="modified">{trainingTexts("Modified")}</Tag>;

/** The heaviest load of sets as a number, to find that of a lift. */
const kilos = (line: StepsSetLine) => forceKilos(stepsTopLoad(line));

/** The band of the results (`drawScores`): each scored part, the heaviest set of each lift, and the RPE. */
function ScoreSummary({ parts, rpe }: { parts: readonly StepsCorrected[]; rpe: number | null }) {
  const items = parts.flatMap((part) => {
    const scores = stepsIsScored(part)
      ? [stepsScoreSaid(part, words)]
      : part.type === "strength"
        ? part.blocks.flatMap((block) => {
            const sets = block.lines as readonly StepsSetLine[];
            const [first] = sets;
            if (!block.lift || !first) return [];
            const top = sets.reduce((best, line) => (kilos(line) > kilos(best) ? line : best), first);
            const load = stepsTopLoad(top);
            return [load ? `${block.lift.name} ${correctTexts("Load", load)}` : block.lift.name];
          })
        : [];
    return scores.length > 0 ? [{ part, scores }] : [];
  });
  if (items.length === 0 && rpe === null) return null;
  return (
    <div className="score-band">
      <p className="score-hero">
        {items.map(({ part, scores }, at) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: two parts may be the same.
          <span key={at} className="score-hero-item">
            {items.length > 1 && (
              <>
                <span className="score-kind">{stepsTitleOf(part, words)}</span>{" "}
              </>
            )}
            <span className="num">
              {scores.join(", ")}
              {stepsIsScored(part) && stepsCorrectionIsRescored(part) && (
                <>
                  {" "}
                  <ModifiedTag />
                </>
              )}
            </span>
          </span>
        ))}
      </p>
      {rpe !== null && (
        <span className={`rpe-chip rpe-${rpe} num`} title={rpeWords(rpe as Rpe)}>
          {trainingTexts("Rpe.Chip", String(rpe))}
        </span>
      )}
    </div>
  );
}
