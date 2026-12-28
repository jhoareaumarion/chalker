import { catalogues } from "../../../catalogues";
import { ActionMenu } from "../../../components/ActionMenu";
import { Button } from "../../../components/Button";
import { classes } from "../../../components/classes";
import { Icon } from "../../../components/Icon";
import type { Rpe } from "../../../components/RpeChip";
import { rpeWords } from "../../../components/RpeChip";
import { Tag } from "../../../components/Tag";
import { TextArea } from "../../../components/TextArea";
import { planStepsIsChanged, planStepsWhysOf } from "../../../rules/plan-steps";
import { SESSION_INPUT_MAX_PARTS } from "../../../rules/session-input";
import { SESSION_NOTES_MAX_LENGTH } from "../../../rules/session-rules";
import { stepsBenchmarkChanges } from "../../../rules/steps-benchmark";
import {
  type StepsStep,
  stepsAsksFirst,
  stepsFirstOf,
  stepsIsAtClass,
  stepsWithPartMoved,
} from "../../../rules/steps-flow";
import { stepsIsScored } from "../../../rules/steps-rules";
import { stepsDaySaid, stepsScoreSaid, stepsTitleOf } from "../../../rules/steps-text";
import { trainingTexts } from "../../../texts/texts";
import { texts as bookingTexts } from "../../bookings/words";
import { BenchmarkChanges } from "../BenchmarkChanges";
import { StepLink } from "../StepLink";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, useStep } from "../step";
import { movesOf } from "./LineItem";
import { PartEntry } from "./PartEntry";
import { ProposalBasis, ProposalRows } from "./ProposalBasis";
import { useProposalLifts } from "./ProposalLifts";
import { useMenuFocus } from "./useMenuFocus";

/** All that was entered, each thing leading to its page, and the button that saves. */
export function SummaryStep() {
  const step = useStep();
  const { entry, ahead, performed, saving, source, change, go, save } = step;
  const { proposal } = entry;
  const data = { ...source, catalogue: catalogues.movements, benchmarks: catalogues.benchmarks };
  const { parts, rpe, title, said } = entry;
  const lifted = useProposalLifts(proposal, parts);
  /** The score and the RPE come before the session is saved. */
  const asks = stepsAsksFirst(entry, ahead);
  /** An entry that opened with its parts lists them nowhere else: one is added, moved and removed here. */
  const lists = title !== null;
  const menus = lists && parts.length > 1;
  const { list, add, focusMenu } = useMenuFocus<HTMLOListElement>();
  const move = (p: number, by: -1 | 1) => {
    change((now) => stepsWithPartMoved(now, p, by));
    focusMenu(p + by);
  };
  const remove = (p: number) => {
    change((now) => ({ ...now, parts: now.parts.toSpliced(p, 1) }));
    // The one that is left alone has no menu: the button that adds one takes the focus.
    focusMenu(Math.min(p, parts.length - 2));
  };
  // A run counts a rest down between two parts only.
  const passed = ahead && [parts.at(0), parts.at(-1)].some((part) => part?.type === "rest");
  const dateOnly = ahead || asks || !parts.some(stepsIsScored);
  const date = (
    <Answer
      title={texts(dateOnly ? "Steps.Summary.Date" : "Steps.End.Title")}
      note={stepsIsAtClass(entry) ? bookingTexts("DateFrom", stepsDaySaid(performed)) : stepsDaySaid(performed)}
      step="end"
    />
  );
  return (
    <StepPage
      title={texts("Steps.Summary.Title")}
      actions={
        <>
          {lists && (
            <Button
              ref={add}
              icon="i-plus"
              disabled={parts.length >= SESSION_INPUT_MAX_PARTS}
              onClick={() => go({ step: "type", part: parts.length, from: "summary" })}
            >
              {texts("Add.Title")}
            </Button>
          )}
          {asks ? (
            <Button look="primary" onClick={() => go({ step: "end", part: 0 })}>
              {texts("Steps.Continue")}
            </Button>
          ) : (
            <Button look="primary" icon="i-check" busy={saving} onClick={save}>
              {texts(ahead ? "Plan.Submit" : "New.Submit")}
            </Button>
          )}
        </>
      }
    >
      {proposal && (lifted.basis ?? <ProposalBasis proposal={proposal} />)}
      {lifted.advice}
      {said !== null ? (
        <p className="muted">{said}</p>
      ) : (
        ahead && !proposal && <p className="muted">{texts("Field.ScoreLater")}</p>
      )}
      {proposal ? <ProposalRows proposal={proposal}>{date}</ProposalRows> : <ul className="list">{date}</ul>}
      <ol className="stack-sm" ref={list}>
        {parts.map((part, p) => (
          <PartEntry
            // biome-ignore lint/suspicious/noArrayIndexKey: two parts may be the same.
            key={p}
            part={part}
            card={lifted.card(part)}
            onOpen={() => go(stepsFirstOf(entry, p, "summary"))}
            whys={planStepsWhysOf(part)}
            tag={planStepsIsChanged(part) && <Tag look="modified">{trainingTexts("Modified")}</Tag>}
            changes={
              <>
                <BenchmarkChanges differences={stepsBenchmarkChanges(part, data)} />
                {/* What a proposed Renfo aims for is said on its card. */}
                {proposal && part.type === "accessory" && part.words?.trim() && (
                  <p className="muted prewrap">{part.words.trim()}</p>
                )}
              </>
            }
            end={
              <>
                <span className={classes("row-end session-head-chev num", menus && "beside-menu")}>
                  <strong>{!ahead && !asks && stepsIsScored(part) && stepsScoreSaid(part, words)}</strong>
                  <Icon name="i-chevron" />
                </span>
                {menus && (
                  <ActionMenu
                    name={texts("Movements.Actions", stepsTitleOf(part, words))}
                    actions={movesOf(
                      p,
                      parts.length,
                      (by) => move(p, by),
                      () => remove(p),
                    )}
                  />
                )}
              </>
            }
          />
        ))}
      </ol>
      {passed && <p className="hint">{texts("Steps.Summary.Rest")}</p>}
      {!ahead && !asks && (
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
