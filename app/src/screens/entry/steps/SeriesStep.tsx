import { useId, useState } from "react";
import { Button } from "../../../components/Button";
import { Check } from "../../../components/Check";
import { LoadList } from "../../../components/LoadList";
import { MaxLoadField } from "../../../components/MaxLoadField";
import { NumberField } from "../../../components/NumberField";
import { SegmentedChoice } from "../../../components/SegmentedChoice";
import { Stepper } from "../../../components/Stepper";
import {
  FORCE_LOAD_STEPS,
  type ForceTyping,
  forceAllSame,
  forceCanBeSame,
  forceHeavier,
  forceKilos,
  forceLoadsOf,
  forceSettled,
  forceStartOf,
  forceTopOf,
  forceTypingOf,
  forceWithLoad,
  forceWithMax,
  forceWithMore,
  forceWithPlace,
} from "../../../rules/force-typing";
import { STRENGTH_PART_MAX_SETS, STRENGTH_SET_MAX_REPS } from "../../../rules/session";
import { STRENGTH_SET_MAX_PERCENT, STRENGTH_SET_MIN_PERCENT } from "../../../rules/session-rules";
import type { StepsLift, StepsSetLine } from "../../../rules/session-steps";
import { stepsLinesAt, stepsWithLineAt, stepsWithPart } from "../../../rules/steps-flow";
import { newStepsSetLine, stepsKeepSets, stepsMaxOf, stepsTyping, stepsWithPercent } from "../../../rules/steps-rules";
import { stepsLoadHint } from "../../../rules/steps-text";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, errorText, usePart, useStep } from "../step";
import { LiftMaxOf } from "./LiftMaxOf";

/** Sets of a lift: how many, of how many reps, and their loads, by their max or by a % of the 1RM (ADR 0078). */
export function SeriesStep() {
  const step = useStep();
  const { entry, at, change, fail, next } = step;
  const part = usePart();
  const lift = part.blocks[at.block ?? 0]?.lift as StepsLift;
  const kept = at.line === undefined ? undefined : stepsLinesAt(part, at)[at.line];
  const replaced = kept && "sets" in kept ? kept : null;
  const [first] = useState(() => (replaced ? stepsTyping(replaced, lift) : newStepsSetLine(lift)));
  const typedOf = ({ typed }: typeof entry) => (typed && "sets" in typed.line ? stepsTyping(typed.line, lift) : first);
  const line = typedOf(entry);
  const typing = line.typing ?? forceTypingOf([]);
  const update = (changed: (line: StepsSetLine) => StepsSetLine) =>
    change((now) => ({ ...now, typed: { at, line: changed(typedOf(now)) } }));
  const set = (more: Partial<StepsSetLine>) => update((now) => ({ ...now, ...more }));
  const setTyping = (changed: (typing: ForceTyping) => ForceTyping) =>
    update((now) => ({ ...now, typing: changed(now.typing ?? typing) }));

  const keep = () => {
    const { line: right, wrong, ...more } = stepsKeepSets(part, line, replaced);
    if (right) return next(stepsWithPart(entry, at.part, (each) => stepsWithLineAt(each, at, right)));
    const message = {
      sets: () => errorText("setCountInvalid"),
      reps: () => errorText("setRepsInvalid"),
      pct: () => errorText("setPercentInvalid"),
      loadRequired: () => errorText("setLoadRequired"),
      load: () => texts("Steps.Figures.LoadInvalid"),
    }[wrong]();
    const place = "set" in more && more.set !== undefined ? { line: more.set } : {};
    fail({ field: wrong === "loadRequired" ? "load" : wrong, message, ...place });
  };

  // Without a 1RM a % means nothing, but sets saved with one keep it.
  const noMax = !stepsMaxOf(lift) && !replaced?.pct;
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
      <SegmentedChoice
        label={texts("Steps.Force.By")}
        options={[
          { value: "kg", text: texts("Steps.Force.By.Kg") },
          { value: "percent", text: texts("Steps.Force.By.Percent"), disabled: noMax },
        ]}
        value={typing.by}
        onChange={(by) => setTyping((now) => ({ ...now, by }))}
        hint={noMax && texts("Steps.Force.By.NoMax")}
      />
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
      {typing.by === "kg" ? (
        <Loads typing={typing} sets={setsOf(line)} onChange={setTyping} />
      ) : (
        <>
          <Stepper
            label={texts("Steps.Force.Series.Percent")}
            less={texts("Steps.Force.Series.Percent.Less")}
            more={texts("Steps.Force.Series.Percent.More")}
            min={STRENGTH_SET_MIN_PERCENT}
            max={STRENGTH_SET_MAX_PERCENT}
            by={5}
            unit="%"
            value={line.pct}
            onChange={(pct) => update((now) => stepsWithPercent(now, lift, pct))}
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
        </>
      )}
      {part.warmSets && (
        <Check checked={line.warm} onChange={(warm) => set({ warm })}>
          {texts("Field.Warmup")}
        </Check>
      )}
    </StepPage>
  );
}

/** As many rows as there are sets; none while their number is not one. */
const setsOf = ({ sets }: StepsSetLine) =>
  /^\d+$/.test(sets.trim()) ? Math.min(STRENGTH_PART_MAX_SETS, Number(sets)) : 0;

interface LoadsProps {
  typing: ForceTyping;
  sets: number;
  onChange: (changed: (typing: ForceTyping) => ForceTyping) => void;
}

/** The max and the set that has it, then the load of each set, all of them optional. */
function Loads({ typing, sets, onChange }: LoadsProps) {
  const step = useStep();
  const id = useId();
  const [said, setSaid] = useState("");
  if (sets === 0) return null;

  const loads = forceLoadsOf(typing, sets);
  const top = forceTopOf(typing, sets);
  const heavier = forceHeavier(typing, sets);
  const refused = errorOf(step, "load");
  const wrong = step.error?.line ?? top;
  return (
    <>
      <MaxLoadField
        label={texts("Steps.Force.Max")}
        value={typing.max}
        onChange={(max) => onChange((now) => forceWithMax(now, sets, max))}
        place={top}
        sets={sets}
        onPlace={(place) => onChange((now) => forceWithPlace(now, sets, place))}
        hint={heavier && texts("Steps.Force.Max.Heavier", String(heavier.set + 1), heavier.load)}
        error={refused && wrong === top ? refused : undefined}
      />
      <div className="stack-sm">
        <p className="label" id={id}>
          {texts("Steps.Force.Loads")}
        </p>
        <p className="hint">{texts("Steps.Force.Loads.Hint")}</p>
        <LoadList
          labelledBy={id}
          loads={loads}
          top={forceKilos(typing.max) > 0 ? top : null}
          steps={FORCE_LOAD_STEPS}
          canAdd={(at) => forceStartOf(loads, at) > 0}
          onAdd={(at, kg) => {
            const { load } = forceWithMore(typing, sets, at, kg);
            setSaid(texts("Steps.Force.Loads.Said", String(at + 1), load));
            onChange((now) => forceWithMore(now, sets, at, kg).typing);
          }}
          onChange={(at, load) => onChange((now) => forceWithLoad(now, sets, at, load))}
          onLeave={() => forceSettled(typing, sets) !== typing && onChange((now) => forceSettled(now, sets))}
          error={refused && wrong !== top ? { set: wrong, text: refused } : undefined}
        />
        <p role="status" className="visually-hidden">
          {said}
        </p>
        {forceCanBeSame(typing, sets) && (
          <Button block icon="i-copy" onClick={() => onChange((now) => forceAllSame(now, sets))}>
            {texts("Steps.Force.Same")}
          </Button>
        )}
      </div>
    </>
  );
}
