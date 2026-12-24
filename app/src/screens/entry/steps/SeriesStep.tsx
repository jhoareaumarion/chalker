import { useState } from "react";
import { Button } from "../../../components/Button";
import { Check } from "../../../components/Check";
import { NumberField } from "../../../components/NumberField";
import { Stepper } from "../../../components/Stepper";
import { STRENGTH_PART_MAX_SETS, STRENGTH_SET_MAX_REPS } from "../../../rules/session";
import { STRENGTH_SET_MAX_PERCENT, STRENGTH_SET_MIN_PERCENT } from "../../../rules/session-rules";
import type { StepsLift, StepsSetLine } from "../../../rules/session-steps";
import { stepsLinesAt, stepsWithLineAt, stepsWithPart } from "../../../rules/steps-flow";
import { newStepsSetLine, stepsKeepSets, stepsWithPercent } from "../../../rules/steps-rules";
import { stepsLoadHint } from "../../../rules/steps-text";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, errorText, usePart, useStep } from "../step";
import { LiftMaxOf } from "./LiftMaxOf";

/** Sets of a lift that are the same: how many, of how many reps, at what % and load. The load follows the %. */
export function SeriesStep() {
  const step = useStep();
  const { entry, at, change, fail, next } = step;
  const part = usePart();
  const lift = part.blocks[at.block ?? 0]?.lift as StepsLift;
  const kept = at.line === undefined ? undefined : stepsLinesAt(part, at)[at.line];
  const replaced = kept && "sets" in kept ? kept : null;
  const [first] = useState(() => replaced ?? newStepsSetLine(lift));
  const line = entry.typed && "sets" in entry.typed.line ? entry.typed.line : first;
  const set = (more: Partial<StepsSetLine>) => change((now) => ({ ...now, typed: { at, line: { ...line, ...more } } }));

  const keep = () => {
    const { line: right, wrong } = stepsKeepSets(part, line, replaced);
    if (right) return next(stepsWithPart(entry, at.part, (each) => stepsWithLineAt(each, at, right)));
    const message = {
      sets: () => errorText("setCountInvalid"),
      reps: () => errorText("setRepsInvalid"),
      pct: () => errorText("setPercentInvalid"),
      loadRequired: () => errorText("setLoadRequired"),
      load: () => texts("Steps.Figures.LoadInvalid"),
    }[wrong]();
    fail({ field: wrong === "loadRequired" ? "load" : wrong, message });
  };

  return (
    <StepPage
      title={texts("Steps.Force.Series.Title")}
      onSubmit={keep}
      actions={
        <Button type="submit" look="primary">
          {texts("Steps.Continue")}
        </Button>
      }
    >
      <LiftMaxOf lift={lift} />
      <Stepper
        label={texts("Steps.Force.Series.Sets")}
        less={texts("Steps.Force.Series.Sets.Less")}
        more={texts("Steps.Force.Series.Sets.More")}
        min={1}
        max={STRENGTH_PART_MAX_SETS}
        value={line.sets}
        onChange={(sets) => set({ sets })}
        error={errorOf(step, "sets")}
      />
      <Stepper
        label={texts("Steps.Force.Series.Reps")}
        less={texts("Steps.Force.Series.Reps.Less")}
        more={texts("Steps.Force.Series.Reps.More")}
        min={1}
        max={STRENGTH_SET_MAX_REPS}
        value={line.reps}
        onChange={(reps) => set({ reps })}
        error={errorOf(step, "reps")}
      />
      <Stepper
        label={texts("Steps.Force.Series.Percent")}
        less={texts("Steps.Force.Series.Percent.Less")}
        more={texts("Steps.Force.Series.Percent.More")}
        min={STRENGTH_SET_MIN_PERCENT}
        max={STRENGTH_SET_MAX_PERCENT}
        by={5}
        unit="%"
        value={line.pct}
        onChange={(pct) => set(stepsWithPercent(line, lift, pct))}
        error={errorOf(step, "pct")}
      />
      <NumberField
        label={texts("Steps.Force.Series.Load")}
        decimal
        unit="kg"
        maxLength={6}
        value={line.load}
        onChange={(load) => set({ load })}
        hint={stepsLoadHint(lift, line.pct, words)}
        error={errorOf(step, "load")}
      />
      {part.warmSets && (
        <Check checked={line.warm} onChange={(warm) => set({ warm })}>
          {texts("Field.Warmup")}
        </Check>
      )}
    </StepPage>
  );
}
