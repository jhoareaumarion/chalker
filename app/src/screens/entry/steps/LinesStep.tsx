import { Alert } from "../../../components/Alert";
import { Button } from "../../../components/Button";
import { Computed } from "../../../components/Computed";
import { ErrorMessage } from "../../../components/ErrorMessage";
import { Icon } from "../../../components/Icon";
import { Stepper } from "../../../components/Stepper";
import { partTextDuration } from "../../../rules/part-text";
import { PART_MOVEMENT_MAX_PER_PART, SESSION_PART_MAX_BLOCK_ROUNDS } from "../../../rules/session";
import {
  type StepsPlace,
  stepsMovementsAt,
  stepsWithBlockAdded,
  stepsWithLineMoved,
  stepsWithoutLine,
  stepsWithPart,
} from "../../../rules/steps-flow";
import {
  newStepsBlock,
  stepsInBlocks,
  stepsIsMax,
  stepsLineCount,
  stepsProblemOf,
  stepsTurnOf,
} from "../../../rules/steps-rules";
import { stepsBlockSaid, stepsLineSaid, stepsProblemSaid, stepsTurnsSaid } from "../../../rules/steps-text";
import { StepLink } from "../StepLink";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, usePart, useStep } from "../step";
import { LineItem, movesOf } from "./LineItem";
import { useMenuFocus } from "./useMenuFocus";

/** The movements of a round, of a block or of the buy-in, in order. */
export function LinesStep() {
  const step = useStep();
  const { entry, at, change, fail, go, next } = step;
  const part = usePart();
  const { list, add, focusMenu } = useMenuFocus<HTMLOListElement>();
  const lines = stepsMovementsAt(part, at);
  const block = at.block ?? 0;
  const inBlocks = !at.buyIn && stepsInBlocks(part);
  const full = stepsLineCount(part) >= PART_MOVEMENT_MAX_PER_PART;
  const place = (to: Omit<StepsPlace, "part" | "buyIn" | "block">): StepsPlace => ({
    part: at.part,
    buyIn: at.buyIn,
    block: at.block,
    ...to,
  });
  const relist = (changed: typeof part, focus: number) => {
    fail(null);
    change((now) => stepsWithPart(now, at.part, () => changed));
    focusMenu(focus);
  };

  const problem = stepsProblemOf(part);
  /** What is wrong here, said on the page; what is wrong in another block is said there: the next page leads to it. */
  const isRight = () => {
    if (at.buyIn) {
      if (lines.length > 0) return true;
      fail({ field: "list", message: texts("Steps.Round.Empty") });
      return false;
    }
    if (!problem || ("block" in problem && problem.block !== block)) return true;
    const field =
      problem.code === "blockRoundsInvalid"
        ? "rounds"
        : problem.code === "minuteNotFilled" || problem.code === "turnOverTotal"
          ? "duration"
          : "list";
    fail({ field, message: stepsProblemSaid(problem, words) });
    return false;
  };
  const addBlock = () => {
    // The movements of this block first; one already added and left empty is the one to fill.
    if (lines.length === 0) return fail({ field: "list", message: texts("Steps.Round.Empty") });
    if (!isRight()) return;
    const added = stepsWithBlockAdded(part, newStepsBlock());
    go(
      { step: "round", part: at.part, block: added.block, from: at.from },
      stepsWithPart(entry, at.part, () => added.part),
    );
  };

  const title = at.buyIn
    ? "Steps.BuyIn.Title"
    : part.type === "emom"
      ? "Steps.Emom.Title"
      : inBlocks
        ? "Steps.Blocks.Title"
        : "Steps.Round.Title";
  const minuteError = errorOf(step, "duration");
  const listError = errorOf(step, "list");
  return (
    <StepPage
      title={texts(title)}
      onSubmit={() => isRight() && next()}
      actions={
        <>
          {inBlocks && (
            <Button icon="i-plus" disabled={full} onClick={addBlock}>
              {texts("Steps.Block.Add")}
            </Button>
          )}
          <Button type="submit" look="primary">
            {texts("Steps.Continue")}
          </Button>
        </>
      }
    >
      {at.buyIn && <p className="muted">{texts("Steps.BuyIn.Hint")}</p>}
      {inBlocks && (
        <div className="stack">
          <OtherBlocks />
          <Stepper
            label={texts("Steps.Block.Rounds")}
            less={texts("Steps.Block.Rounds.Less")}
            more={texts("Steps.Block.Rounds.More")}
            min={1}
            max={SESSION_PART_MAX_BLOCK_ROUNDS}
            value={part.blocks[block]?.rounds ?? ""}
            onChange={(typed) =>
              change((now) =>
                stepsWithPart(now, at.part, (each) => ({
                  ...each,
                  blocks: each.blocks.map((one, b) => (b === block ? { ...one, rounds: typed.trim() } : one)),
                })),
              )
            }
            error={errorOf(step, "rounds")}
          />
        </div>
      )}
      {minuteError && (
        <Alert kind="error" role="alert">
          {minuteError}
        </Alert>
      )}
      {lines.length > 0 && (
        <ol className="list" ref={list}>
          {lines.map((line, i) => (
            <LineItem
              // biome-ignore lint/suspicious/noArrayIndexKey: a movement may be there twice, and a line holds no state.
              key={i}
              title={line.name}
              note={stepsLineSaid(part, line, words)}
              figure={line.name}
              onOpen={() => go(place({ step: "figures", line: i }))}
              actions={movesOf(
                i,
                lines.length,
                (by) => relist(stepsWithLineMoved(part, at, i, by), i + by),
                () => relist(stepsWithoutLine(part, at, i), Math.min(i, lines.length - 2)),
              )}
            />
          ))}
        </ol>
      )}
      {/* How many turns of the movements an EMOM holds. */}
      {part.type === "emom" && !problem && (
        <Computed label={texts("Steps.Emom.Turn", partTextDuration(stepsTurnOf(part.lines)))}>
          {stepsTurnsSaid(part, words)}
        </Computed>
      )}
      {!at.buyIn && stepsIsMax(part) && <p className="hint">{texts("Steps.Round.MaxHint")}</p>}
      <div className="stack-sm">
        <Button ref={add} block icon="i-plus" disabled={full} onClick={() => go(place({ step: "moves", back: true }))}>
          {texts("Steps.Round.Add")}
        </Button>
        {listError && (
          <div role="alert">
            <ErrorMessage id="entry-list-error">{listError}</ErrorMessage>
          </div>
        )}
      </div>
    </StepPage>
  );
}

/** The other blocks that have movements, each opened again by its row. */
function OtherBlocks() {
  const { at, go } = useStep();
  const part = usePart();
  const others = part.blocks.flatMap((block, b) => (b !== (at.block ?? 0) && block.lines.length > 0 ? [b] : []));
  if (others.length === 0) return null;
  return (
    <ul className="list">
      {others.map((b) => {
        const { title, lines } = stepsBlockSaid(part, b, words);
        return (
          <li key={b}>
            <StepLink
              className="row"
              onOpen={() => {
                go({ step: "round", part: at.part, block: b, from: at.from });
              }}
            >
              <span className="row-main">
                <span className="row-title">{title}</span>
                <br />
                <span className="muted small num">{lines}</span>
              </span>
              <Icon name="i-chevron" />
            </StepLink>
          </li>
        );
      })}
    </ul>
  );
}
