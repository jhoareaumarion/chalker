import { useState } from "react";
import { Button } from "../../../components/Button";
import { Check } from "../../../components/Check";
import { FigurePictogram } from "../../../components/FigurePictogram";
import { NumberField } from "../../../components/NumberField";
import { SegmentedChoice } from "../../../components/SegmentedChoice";
import { Segments } from "../../../components/Segments";
import { Stepper } from "../../../components/Stepper";
import { metresChoiceOf } from "../../../rules/metres";
import { PART_MOVEMENT_MAX_REPS, PART_MOVEMENT_MAX_SETS } from "../../../rules/session";
import { partFormNumber } from "../../../rules/session-form";
import {
  PART_MOVEMENT_MAX_INTERVAL_SECONDS,
  PART_MOVEMENT_MAX_REST_SECONDS,
  PART_MOVEMENT_MIN_INTERVAL_SECONDS,
  PART_MOVEMENT_MIN_REST_SECONDS,
} from "../../../rules/session-rules";
import type { StepsLine } from "../../../rules/session-steps";
import { standardsValues } from "../../../rules/standards";
import { stepsMovementsAt, stepsWithLineAt, stepsWithPart } from "../../../rules/steps-flow";
import {
  newStepsLine,
  STEPS_BALL_KG,
  STEPS_USUAL_COUNTS,
  STEPS_USUAL_METRES,
  STEPS_USUAL_SECONDS,
  STEPS_USUAL_SHORT_METRES,
  stepsEmomMax,
  stepsInTurn,
  stepsKeepLine,
  stepsStartCount,
} from "../../../rules/steps-rules";
import { stepsMaxSaid } from "../../../rules/steps-text";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, errorText, usePart, useStep } from "../step";
import { chosenMovement } from "./chosen";
import { Duration } from "./Duration";

/** What is asked of one movement: how many, in what, and its load. Only the fields that it takes. */
export function FiguresStep() {
  const step = useStep();
  const { entry, at, source, change, fail, next } = step;
  const part = usePart();
  const isRenfo = part.type === "accessory";
  const inTurn = stepsInTurn(part);
  /** The movement is, or would be, alone in the rounds: only then can it be in max. */
  const alone = part.type === "amrap" && !at.buyIn && part.lines.every((_, i) => i === at.line);

  const [first] = useState((): StepsLine => {
    const { typed } = entry;
    if (typed && !("sets" in typed.line)) return typed.line;
    const kept = at.line === undefined ? undefined : stepsMovementsAt(part, at)[at.line];
    if (kept) return kept;
    const { movement, start } = chosenMovement(source, at.movement ?? "");
    return newStepsLine(part, movement, "", start);
  });
  const typed = entry.typed && !("sets" in entry.typed.line) ? entry.typed.line : first;
  const emomMax = stepsEmomMax(part, typed);
  // With another movement in the rounds of an AMRAP, one in max is given its figure.
  const line = { ...typed, max: typed.max && (alone || emomMax !== null) };
  const set = (more: Partial<StepsLine>) => change((now) => ({ ...now, typed: { at, line: { ...line, ...more } } }));
  /** Another way to count: what was wrong with the former one is not said any more. */
  const turn = (more: Partial<StepsLine>) => {
    fail(null);
    set(more);
  };

  const keep = () => {
    const { line: kept, wrong } = stepsKeepLine(part, line);
    if (kept) return next(stepsWithPart(entry, at.part, (each) => stepsWithLineAt(each, at, kept)));
    const message = {
      series: () => errorText("movementSetCountInvalid"),
      n: () => texts(line.count === "reps" ? "Steps.Figures.RepsInvalid" : "Steps.Figures.VolumeInvalid"),
      load: () => texts("Steps.Figures.LoadInvalid"),
    }[wrong]();
    fail({ field: wrong === "series" ? "sets" : wrong, message });
  };

  const { count, load } = line;
  const unit = count === "cal" || count === "m" ? count : null;
  const choice = isRenfo || inTurn ? null : metresChoiceOf(line.name);
  const short = metresChoiceOf(line.name) !== null;
  const usual = count === "m" ? (short ? STEPS_USUAL_SHORT_METRES : STEPS_USUAL_METRES) : STEPS_USUAL_COUNTS;
  // A movement of a Renfo held for a time has a load of its own, typed.
  const held = isRenfo && count === "s";
  const pairable = load === "dumbbell" || load === "kettlebell";
  const values =
    held || load === "" || load === "barbell"
      ? null
      : (load === "ball" ? STEPS_BALL_KG : standardsValues(load)).map(partFormNumber);
  const offered = values && typed.value !== "" && !values.includes(line.value) ? [...values, line.value] : values;
  const countError = errorOf(step, "n");
  const hint = part.withBuyIn && part.buyIn.length > 0 ? "Steps.Figures.Max.Hint.BuyIn" : "Steps.Figures.Max.Hint";
  return (
    <StepPage
      title={line.name}
      picture={
        <span className="lift-picks step-figure">
          <FigurePictogram movement={line.name} />
        </span>
      }
      onSubmit={keep}
      actions={
        <Button type="submit" look="primary">
          {texts(at.line === undefined ? "Steps.Figures.Add" : "Steps.Figures.Save")}
        </Button>
      }
    >
      {Number(first.series) > 1 && (
        <Stepper
          label={texts("Edit.Sets.Count")}
          less={texts("Edit.Sets.Less")}
          more={texts("Edit.Sets.More")}
          min={1}
          max={PART_MOVEMENT_MAX_SETS}
          value={line.series}
          onChange={(series) => set({ series: series.trim() })}
          error={errorOf(step, "sets")}
        />
      )}
      {line.machine && (
        <SegmentedChoice
          label={texts("Steps.Figures.CountIn")}
          options={[
            { value: "cal", text: texts("Steps.Figures.Calories") },
            { value: "m", text: texts("Steps.Figures.Metres") },
          ]}
          value={count}
          onChange={(chosen) => turn({ count: chosen, n: stepsStartCount(chosen, line.name) })}
        />
      )}
      {choice && (
        <SegmentedChoice
          label={texts("Steps.Figures.CountIn")}
          options={choice.map((value) => ({
            value,
            text: texts(value === "m" ? "Steps.Figures.Metres" : "Sets.Reps"),
          }))}
          value={count}
          onChange={(chosen) => turn({ count: chosen, n: stepsStartCount(chosen, line.name) })}
        />
      )}
      {count !== "s" && alone && (
        <SegmentedChoice
          label={texts("Steps.Figures.Goal")}
          options={[
            { value: "count", text: texts("Steps.Figures.Goal.Count") },
            { value: "max", text: stepsMaxSaid(line, words) },
          ]}
          value={line.max ? "max" : "count"}
          onChange={(goal) => turn({ max: goal === "max" })}
        />
      )}
      {isRenfo && line.takesReps && (
        <SegmentedChoice
          label={texts("Steps.Figures.Goal")}
          options={[
            { value: "reps", text: texts("Steps.Figures.Kind.Reps") },
            { value: "s", text: texts("Steps.Figures.Kind.Time") },
          ]}
          value={count}
          onChange={(kind) => turn({ count: kind })}
        />
      )}
      {line.max && !emomMax && <p className="hint">{texts(unit ? `${hint}.${unit}` : hint)}</p>}
      {count === "s" ? (
        <Duration
          label={texts("Steps.Duration")}
          value={Number(line.seconds)}
          onChange={(seconds) => set({ seconds: String(seconds) })}
          usual={isRenfo ? STEPS_USUAL_SECONDS.renfo : STEPS_USUAL_SECONDS.other}
          least={inTurn ? PART_MOVEMENT_MIN_INTERVAL_SECONDS : PART_MOVEMENT_MIN_REST_SECONDS}
          most={inTurn ? PART_MOVEMENT_MAX_INTERVAL_SECONDS : PART_MOVEMENT_MAX_REST_SECONDS}
        />
      ) : (
        !line.max && (
          <>
            <Stepper
              label={texts(
                count === "cal" ? "Steps.Figures.Calories" : count === "m" ? "Steps.Figures.Distance" : "Sets.Reps",
              )}
              less={texts("Steps.Figures.Less")}
              more={texts("Steps.Figures.More")}
              min={1}
              max={unit ? 9999 : PART_MOVEMENT_MAX_REPS}
              by={unit === "m" ? (short ? 5 : 100) : 1}
              unit={unit ?? texts("Unit.Reps")}
              value={line.n}
              onChange={(n) => set({ n: n.trim() })}
              error={countError}
            />
            <Segments
              name={texts("Steps.Figures.Usual")}
              look="values"
              options={usual.map((each) => ({ value: String(each), text: String(each) }))}
              value={usual.includes(Number(line.n)) ? line.n : null}
              onChange={(n) => set({ n })}
            />
          </>
        )
      )}
      {emomMax && (
        <SegmentedChoice
          label={texts("Steps.Figures.Goal")}
          options={[
            { value: "free", text: texts("Steps.Figures.Goal.Free") },
            { value: "max", text: stepsMaxSaid(line, words) },
          ]}
          value={line.max ? "max" : "free"}
          onChange={(goal) => turn({ max: goal === "max" })}
        />
      )}
      {line.max && emomMax && <p className="hint">{texts(`Steps.Emom.Max.Hint.${emomMax}`)}</p>}
      {offered && (
        <div className="stack-sm">
          <SegmentedChoice
            label={texts(load === "box" ? "Steps.Figures.Height" : "Steps.Figures.Load")}
            look="values"
            options={offered.map((value) => ({ value, text: value }))}
            value={line.value}
            onChange={(value) => set({ value })}
          />
          {pairable && (
            <Check checked={line.pair} onChange={(pair) => set({ pair })}>
              {texts("Steps.Figures.Pair")}
            </Check>
          )}
        </div>
      )}
      {(held ? load !== "box" : load === "barbell") && (
        <div className="stack-sm">
          <NumberField
            label={texts(held ? "Steps.Figures.Load" : "Steps.Figures.Barbell")}
            optional
            decimal
            unit="kg"
            maxLength={6}
            value={held ? line.kg : line.value}
            onChange={(kg) => set(held ? { kg } : { value: kg })}
            error={errorOf(step, "load")}
          />
          {held && pairable && (
            <Check checked={line.kgPair} onChange={(kgPair) => set({ kgPair })}>
              {texts("Steps.Figures.Pair")}
            </Check>
          )}
        </div>
      )}
    </StepPage>
  );
}
