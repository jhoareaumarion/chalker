import { type ReactNode, useId } from "react";
import { Button } from "../../components/Button";
import { Check } from "../../components/Check";
import { DieButton } from "../../components/DieButton";
import { ErrorMessage } from "../../components/ErrorMessage";
import { Icon } from "../../components/Icon";
import { List } from "../../components/List";
import { MovementRow } from "../../components/MovementRow";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { Stepper } from "../../components/Stepper";
import { TextArea } from "../../components/TextArea";
import { partTextAboutMinutes } from "../../rules/part-text";
import {
  PART_MOVEMENT_MAX_PER_PART,
  SESSION_PART_DESCRIPTION_MAX_LENGTH,
  SESSION_PART_MAX_BLOCK_ROUNDS,
} from "../../rules/session";
import { STRENGTH_PART_NOTE_MAX_LENGTH } from "../../rules/session-rules";
import type { StepsLine, StepsPart, StepsSetLine } from "../../rules/session-steps";
import type { StepsCorrected } from "../../rules/steps-correct";
import {
  type StepsPlace,
  stepsWithBlockAdded,
  stepsWithLineMoved,
  stepsWithoutLine,
  stepsWithPart,
} from "../../rules/steps-flow";
import {
  newStepsBlock,
  stepsForceSeconds,
  stepsInBlocks,
  stepsIsMax,
  stepsLineCount,
  stepsMaxUnit,
  stepsProblemOf,
  stepsTurnOf,
  stepsWithWay,
} from "../../rules/steps-rules";
import { stepsLineSaid, stepsLoadSaid, stepsProblemSaid, stepsSetsSaid, stepsTypeName } from "../../rules/steps-text";
import { proposalTexts } from "../entry/proposal";
import { StepLink } from "../entry/StepLink";
import { StepPage } from "../entry/StepPage";
import { texts, words } from "../entry/source";
import { LineItem, movesOf } from "../entry/steps/LineItem";
import { useMenuFocus } from "../entry/steps/useMenuFocus";
import type { Correction } from "./Correct";
import { correctTexts } from "./words";

/** What the lines of a part that was proposed have: a die, and « Changer » in their menu. */
export interface PartDraws {
  readonly onRoll: (at: StepsPlace) => void;
  readonly onChoose: (at: StepsPlace) => void;
  /** How many times a die gave a movement, and the last one that did. */
  readonly rolled: { readonly at: string; readonly times: number } | null;
}

/** A line, among those of the blocks of its part. */
export const lineKey = ({ block = 0, line = 0 }: StepsPlace) => `${block}-${line}`;

interface Group {
  readonly title: string;
  readonly block?: number;
  readonly buyIn?: boolean;
  readonly lines: readonly (StepsLine | StepsSetLine)[];
  /** The rounds of the block, when they are asked. */
  readonly rounds?: string;
}

/** `drawPart` of steps-edit.js: the lists a part has. */
function groupsOf(part: StepsPart, sole: boolean): readonly Group[] {
  if (part.type === "strength") {
    return part.blocks.flatMap((block, b) =>
      block.lift ? [{ title: block.lift.name, block: b, lines: block.lines }] : [],
    );
  }
  if (part.bySets || (part.attempt !== null && stepsInBlocks(part))) {
    return [{ title: correctTexts("Edit.Moves"), block: 0, lines: part.blocks[0]?.lines ?? [] }];
  }
  if (stepsInBlocks(part)) {
    return part.blocks.map((block, b) => ({
      // A Renfo that was added or proposed does not number a single block.
      title: sole && part.blocks.length === 1 ? "" : correctTexts("Block", String(b + 1)),
      block: b,
      lines: block.lines,
      rounds: block.rounds,
    }));
  }
  const main = {
    title:
      part.type === "emom"
        ? part.turn === false
          ? correctTexts("Edit.Moves")
          : ""
        : correctTexts(stepsIsMax(part) && part.withBuyIn ? "BuyIn.Then" : "Run.Wod.Lines.AmrapPart"),
    lines: part.lines,
  };
  return part.withBuyIn ? [{ title: correctTexts("BuyIn"), buyIn: true, lines: part.buyIn }, main] : [main];
}

const clock = (seconds: number) => `${Math.trunc(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;

function timeSaid(part: StepsPart): string {
  const restSaid = stepsForceSeconds(part);
  const time =
    part.type === "for_time"
      ? part.withCap
        ? correctTexts("Edit.Cap", part.cap)
        : correctTexts("Edit.Cap.None")
      : part.every
        ? correctTexts("Edit.Every.Said", part.count, clock(Number(part.every)))
        : restSaid !== null
          ? correctTexts("Edit.SetRest", partTextAboutMinutes(restSaid), clock(Number(part.setRest)))
          : correctTexts("Edit.Minutes", part.duration);
  const times = Number(part.times) > 1 ? correctTexts("Edit.Times", part.times) : "";
  return [time, times].filter(Boolean).join(" · ");
}

export interface CorrectPartProps {
  correction: Pick<Correction, "entry" | "place" | "error" | "change" | "fail" | "go" | "home">;
  /** For a part of a proposed session, whose movements can be drawn. */
  draws?: PartDraws | undefined;
  /** What the die said, above the movements. */
  said?: ReactNode;
}

/** The page of one part of the session being corrected (#767), or of one that was proposed (#1117). */
export function CorrectPart({ correction, draws, said }: CorrectPartProps) {
  const { entry, place, error, change, fail, go, home } = correction;
  const part = entry.parts[place.part];
  const heads = useId();
  // After a line is moved or removed, the focus stays in its list.
  const { list: root, focusMenu } = useMenuFocus<HTMLDivElement>();
  if (!part) return null;
  const p = place.part;
  const force = part.type === "strength";
  const renfo = part.type === "accessory";
  const full = stepsLineCount(part) >= PART_MOVEMENT_MAX_PER_PART;
  const inBlocks = stepsInBlocks(part);
  const setPart = (changed: (each: StepsPart) => StepsPart) => change((now) => stepsWithPart(now, p, changed));
  const at = (group: Group, step: StepsPlace["step"], more: Partial<StepsPlace> = {}): StepsPlace => ({
    step,
    part: p,
    block: group.block,
    buyIn: group.buyIn,
    ...more,
  });
  const relist = (changed: StepsPart) => {
    fail(null);
    setPart(() => changed);
  };
  const check = () => {
    const problem = stepsProblemOf(part);
    if (part.withBuyIn && part.buyIn.length === 0) {
      return fail({ field: "list", message: texts("Steps.Round.Empty") });
    }
    if (!problem) return home();
    fail({
      field: problem.code === "blockRoundsInvalid" ? "rounds" : "list",
      message: stepsProblemSaid(problem, words),
    });
  };
  const addGroup = () => {
    const empty = part.blocks.findIndex((block) => block.lines.length === 0);
    const added = empty < 0 ? stepsWithBlockAdded(part, newStepsBlock()) : { part, block: empty };
    go(
      { step: "moves", part: p, block: added.block },
      stepsWithPart(entry, p, () => added.part),
    );
  };
  // A Renfo added here says how it goes, as in a new session; a saved one keeps the way it was counted (#811).
  const added = renfo && !(part as StepsCorrected).origin && !part.proposed && part.attempt === null;
  const alone = part.blocks.filter((block) => block.lines.length > 0).length <= 1;
  const wrong = error && error.field !== "rounds" ? error.message : undefined;
  const max = stepsMaxUnit(part);
  return (
    <StepPage
      title={part.attempt ?? stepsTypeName(part.type, words)}
      onSubmit={check}
      actions={
        <>
          {!part.bySets && part.attempt === null && (inBlocks || force) && (
            <Button icon="i-plus" disabled={full} onClick={addGroup}>
              {correctTexts(force ? "Steps.Force.Lift.Add" : "Steps.Block.Add")}
            </Button>
          )}
          <Button type="submit" look="primary">
            {correctTexts("Edit.Ok")}
          </Button>
        </>
      }
    >
      {!renfo && (
        <ul className="list">
          <li>
            <StepLink className="row" onOpen={() => go({ step: part.every ? "every" : "time", part: p })}>
              <span className="row-main">
                <span className="row-title">{texts("Steps.Duration")}</span>
                <br />
                <span className="muted small num">{timeSaid(part)}</span>
              </span>
              <Icon name="i-chevron" />
            </StepLink>
          </li>
        </ul>
      )}
      {added && alone && (
        <SegmentedChoice
          label={texts("Steps.Free.Way")}
          options={[
            { value: "sets", text: texts("Steps.Free.Sets") },
            { value: "rounds", text: texts("Steps.Free.Rounds") },
          ]}
          value={part.bySets ? "sets" : "rounds"}
          onChange={(way) => {
            fail(null);
            setPart((each) => stepsWithWay(each, way === "sets"));
          }}
          hint={texts(part.bySets ? "Steps.Free.Sets.Hint" : "Steps.Free.Rounds.Hint")}
        />
      )}
      {added && !alone && <p className="hint">{texts("Steps.Free.Blocks.Hint")}</p>}
      {said}
      <div className="stack" ref={root}>
        {groupsOf(part, added || draws !== undefined).map((group, g) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: two blocks may have the same name.
          <section key={g} className="stack-sm" aria-labelledby={group.title ? `${heads}-${g}` : undefined}>
            {group.title && <h2 id={`${heads}-${g}`}>{group.title}</h2>}
            {group.rounds !== undefined && (
              <Stepper
                label={texts("Steps.Block.Rounds")}
                less={texts("Steps.Block.Rounds.Less")}
                more={texts("Steps.Block.Rounds.More")}
                min={1}
                max={SESSION_PART_MAX_BLOCK_ROUNDS}
                value={group.rounds}
                onChange={(typed) =>
                  setPart((each) => ({
                    ...each,
                    blocks: each.blocks.map((one, b) => (b === group.block ? { ...one, rounds: typed.trim() } : one)),
                  }))
                }
                error={error?.field === "rounds" ? error.message : undefined}
              />
            )}
            {group.lines.length > 0 && (
              <List ordered>
                {group.lines.map((line, i) => {
                  const list = at(group, "moves");
                  const set = "sets" in line ? line : null;
                  const move = set ? null : (line as StepsLine);
                  const name = set
                    ? stepsSetsSaid(set, words)
                    : move?.rests
                      ? stepsTypeName("rest", words)
                      : (move?.name ?? "");
                  const moved = (by: -1 | 1) => {
                    relist(stepsWithLineMoved(part, list, i, by));
                  };
                  if (draws && move) {
                    const at = { ...list, step: "figures" as const, line: i };
                    const menus = part.blocks.slice(0, group.block).reduce((sum, { lines }) => sum + lines.length, 0);
                    return (
                      <LineItem
                        // biome-ignore lint/suspicious/noArrayIndexKey: a movement may be there twice.
                        key={i}
                        title={name}
                        note={stepsLineSaid(part, move, words)}
                        figure={move.name}
                        onOpen={() => go({ ...at, step: move.rests ? "rest" : move.rows ? "sets" : "figures" })}
                        die={
                          move.proposed && (
                            <DieButton
                              name={texts("Movements.Random", name)}
                              title={texts("Movements.Random.Short")}
                              onRoll={() => draws.onRoll(at)}
                              rolls={draws.rolled?.at === lineKey(at) ? draws.rolled.times : 0}
                            />
                          )
                        }
                        actions={[
                          ...(move.proposed
                            ? [
                                {
                                  text: proposalTexts("Plan.Area.Change"),
                                  icon: "i-edit" as const,
                                  onSelect: () => draws.onChoose({ ...at, step: "moves" }),
                                },
                              ]
                            : []),
                          ...movesOf(
                            i,
                            group.lines.length,
                            (by) => {
                              moved(by);
                              focusMenu(menus + i + by);
                            },
                            () => {
                              relist(stepsWithoutLine(part, list, i));
                              focusMenu(menus + Math.min(i, group.lines.length - 2));
                            },
                          ),
                        ]}
                      />
                    );
                  }
                  return (
                    <MovementRow
                      // biome-ignore lint/suspicious/noArrayIndexKey: a movement may be there twice.
                      key={i}
                      movement={name}
                      figure={!set}
                      summary={set ? stepsLoadSaid(set, words) : stepsLineSaid(part, line as StepsLine, words)}
                      onOpen={() =>
                        go(
                          at(group, set ? "series" : move?.rests ? "rest" : move?.rows ? "sets" : "figures", {
                            line: i,
                          }),
                        )
                      }
                      onUp={i > 0 ? () => moved(-1) : undefined}
                      onDown={i < group.lines.length - 1 ? () => moved(1) : undefined}
                      onRemove={() => {
                        relist(stepsWithoutLine(part, list, i));
                        root.current?.querySelector<HTMLElement>("h2")?.focus();
                      }}
                    />
                  );
                })}
              </List>
            )}
            <Button block icon="i-plus" disabled={full} onClick={() => go(at(group, force ? "series" : "moves"))}>
              {correctTexts(force ? "Steps.Force.Series.Add" : "Steps.Round.Add")}
            </Button>
          </section>
        ))}
      </div>
      {part.type === "emom" && part.turn !== false && part.lines.length > 0 && !stepsProblemOf(part) && (
        <p className="muted num">{texts("Steps.Emom.Turn", clock(stepsTurnOf(part.lines)))}</p>
      )}
      {max && (
        <p className="hint">{correctTexts(max === "reps" ? "Steps.Round.MaxHint" : `Steps.Round.MaxHint.${max}`)}</p>
      )}
      {wrong && (
        <div role="alert">
          <ErrorMessage id="entry-part-error">{wrong}</ErrorMessage>
        </div>
      )}
      {part.words !== null && (
        <TextArea
          label={correctTexts(force ? "Field.Note" : "Field.Description")}
          optional
          rows={3}
          maxLength={force ? STRENGTH_PART_NOTE_MAX_LENGTH : SESSION_PART_DESCRIPTION_MAX_LENGTH}
          value={part.words}
          onChange={(typed) => setPart((each) => ({ ...each, words: typed }))}
        />
      )}
      {(renfo || part.warm !== null) && (
        <div className="field">
          <Check checked={part.warm === true} onChange={(warm) => setPart((each) => ({ ...each, warm }))}>
            {correctTexts("Field.Warmup")}
          </Check>
          <p className="hint">{correctTexts("Field.Warmup.Hint")}</p>
        </div>
      )}
    </StepPage>
  );
}
