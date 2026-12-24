import { useState } from "react";
import { Button } from "../../../components/Button";
import { Check } from "../../../components/Check";
import { FigurePictogram } from "../../../components/FigurePictogram";
import { NumberField } from "../../../components/NumberField";
import { SegmentedChoice } from "../../../components/SegmentedChoice";
import { Segments } from "../../../components/Segments";
import { Stepper } from "../../../components/Stepper";
import { athleteDefaultFor } from "../../../rules/athlete";
import { movementChoicesFind } from "../../../rules/movement-choices";
import { NEW_MOVEMENT_PREFIX } from "../../../rules/new-session";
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
import { stepsFormModelLoadOf } from "../../../rules/steps-form-model";
import {
  newStepsLine,
  STEPS_BALL_KG,
  STEPS_USUAL_COUNTS,
  STEPS_USUAL_METRES,
  STEPS_USUAL_SECONDS,
  stepsInTurn,
  stepsKeepLine,
  stepsStartCount,
  stepsStartLoad,
} from "../../../rules/steps-rules";
import { StepPage } from "../StepPage";
import { texts } from "../source";
import { errorOf, errorText, usePart, useStep } from "../step";
import { Duration } from "./Duration";

/** What is asked of one movement: how many, in what, and its load. Only the fields that it takes. */
export function FiguresStep() {
  const step = useStep();
  const { entry, at, source, change, fail, next } = step;
  const part = usePart();
  const isRenfo = part.type === "accessory";
  const inTurn = stepsInTurn(part);
  /** The movement is, or would be, alone in the rounds: only then can it be in max reps. */
  const alone = part.type === "amrap" && !at.buyIn && part.lines.every((_, i) => i === at.line);

  const [first] = useState((): StepsLine => {
    const { typed } = entry;
    if (typed && !("sets" in typed.line)) return typed.line;
    const kept = at.line === undefined ? undefined : stepsMovementsAt(part, at)[at.line];
    if (kept) return kept;
    const id = at.movement ?? "";
    const name = id.startsWith(NEW_MOVEMENT_PREFIX) ? id.slice(NEW_MOVEMENT_PREFIX.length) : "";
    const movement = movementChoicesFind(source.choices, id) ?? {
      id,
      name,
      defaultUnit: null,
      implements: null,
      isRest: false,
    };
    const start = stepsStartLoad(
      stepsFormModelLoadOf(movement) ?? "",
      (kind) => athleteDefaultFor(source.athlete, kind),
      source.athlete.sex,
    );
    return newStepsLine(part, movement, "", start);
  });
  const typed = entry.typed && !("sets" in entry.typed.line) ? entry.typed.line : first;
  // With another movement, one in max reps is given its reps.
  const line = { ...typed, max: typed.max && alone };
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
  const usual = count === "m" ? STEPS_USUAL_METRES : STEPS_USUAL_COUNTS;
  // A movement of a Renfo held for a time has a load of its own, typed.
  const held = isRenfo && count === "s";
  const pairable = load === "dumbbell" || load === "kettlebell";
  const values =
    held || load === "" || load === "barbell"
      ? null
      : (load === "ball" ? STEPS_BALL_KG : standardsValues(load)).map(partFormNumber);
  const offered = values && typed.value !== "" && !values.includes(line.value) ? [...values, line.value] : values;
  const countError = errorOf(step, "n");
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
          onChange={(chosen) => turn({ count: chosen, n: stepsStartCount(chosen) })}
        />
      )}
      {count === "reps" && alone && (
        <SegmentedChoice
          label={texts("Steps.Figures.Goal")}
          options={[
            { value: "count", text: texts("Steps.Figures.Goal.Count") },
            { value: "max", text: texts("MaxReps") },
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
      {line.max && (
        <p className="hint">
          {texts(part.withBuyIn && part.buyIn.length > 0 ? "Steps.Figures.Max.Hint.BuyIn" : "Steps.Figures.Max.Hint")}
        </p>
      )}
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
              by={unit === "m" ? 100 : 1}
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
