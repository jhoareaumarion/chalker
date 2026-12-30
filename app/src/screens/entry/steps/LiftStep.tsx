import { Button } from "../../../components/Button";
import { ErrorMessage } from "../../../components/ErrorMessage";
import { PART_MOVEMENT_MAX_PER_PART, STRENGTH_PART_MAX_SETS } from "../../../rules/session";
import type { StepsLift, StepsSetLine } from "../../../rules/session-steps";
import {
  stepsLinesAt,
  stepsWithBlockAdded,
  stepsWithLineMoved,
  stepsWithoutLine,
  stepsWithPart,
} from "../../../rules/steps-flow";
import { newStepsBlock, stepsForceSets, stepsProblemOf } from "../../../rules/steps-rules";
import { stepsLoadSaid, stepsProblemSaid, stepsSetsSaid } from "../../../rules/steps-text";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, usePart, useStep } from "../step";
import { LiftMaxOf } from "./LiftMaxOf";
import { LineItem, movesOf } from "./LineItem";
import { useMenuFocus } from "./useMenuFocus";

/** The sets of one lift of a Force part, « 4 × 3 à 90 % » or « 8 × 1 » with « max 140 kg » a line. */
export function LiftStep() {
  const step = useStep();
  const { entry, at, change, fail, go, next } = step;
  const part = usePart();
  const { list, add, focusMenu } = useMenuFocus<HTMLOListElement>();
  const block = at.block ?? 0;
  const lift = part.blocks[block]?.lift as StepsLift;
  const lines = stepsLinesAt(part, at).filter((line): line is StepsSetLine => "sets" in line);
  const full = stepsForceSets(part) >= STRENGTH_PART_MAX_SETS;
  const here = { part: at.part, block, from: at.from };
  const relist = (changed: typeof part, focus: number) => {
    fail(null);
    change((now) => stepsWithPart(now, at.part, () => changed));
    focusMenu(focus);
  };

  /** What is wrong in another lift is said there: the next page leads to it. */
  const isRight = () => {
    const problem = stepsProblemOf(part);
    if (!problem || ("block" in problem ? problem.block : 0) !== block) return true;
    fail({ field: "list", message: stepsProblemSaid(problem, words) });
    return false;
  };
  const addLift = () => {
    if (!isRight()) return;
    const added = stepsWithBlockAdded(part, newStepsBlock());
    go(
      { step: "moves", part: at.part, block: added.block, from: at.from },
      stepsWithPart(entry, at.part, () => added.part),
    );
  };

  const error = errorOf(step, "list");
  return (
    <StepPage
      title={lift.name}
      onSubmit={() => isRight() && next()}
      actions={
        <>
          <Button icon="i-plus" disabled={full || part.blocks.length >= PART_MOVEMENT_MAX_PER_PART} onClick={addLift}>
            {texts("Steps.Force.Lift.Add")}
          </Button>
          <Button type="submit" look="primary">
            {texts("Steps.Continue")}
          </Button>
        </>
      }
    >
      <LiftMaxOf lift={lift} />
      <ol className="list" ref={list}>
        {lines.map((line, i) => (
          <LineItem
            // biome-ignore lint/suspicious/noArrayIndexKey: two lines may be the same, and a line holds no state.
            key={i}
            title={stepsSetsSaid(line, words)}
            note={stepsLoadSaid(line, words)}
            onOpen={() => go({ step: "series", ...here, line: i, back: true })}
            actions={movesOf(
              i,
              lines.length,
              (by) => relist(stepsWithLineMoved(part, at, i, by), i + by),
              () => relist(stepsWithoutLine(part, at, i), Math.min(i, lines.length - 2)),
            )}
          />
        ))}
      </ol>
      <div className="stack-sm">
        <Button
          ref={add}
          block
          icon="i-plus"
          disabled={full}
          onClick={() => go({ step: "series", ...here, back: true })}
        >
          {texts("Steps.Force.Series.Add")}
        </Button>
        {error && (
          <div role="alert">
            <ErrorMessage id="entry-lift-error">{error}</ErrorMessage>
          </div>
        )}
      </div>
    </StepPage>
  );
}
