import { useState } from "react";
import { Button } from "../../../components/Button";
import { ErrorMessage } from "../../../components/ErrorMessage";
import { Segments } from "../../../components/Segments";
import { SESSION_INPUT_MAX_DURATION_SECONDS } from "../../../rules/session-input";
import { PART_MOVEMENT_MAX_REST_SECONDS, PART_MOVEMENT_MIN_REST_SECONDS } from "../../../rules/session-rules";
import type { StepsPart } from "../../../rules/session-steps";
import { stepsWithPart } from "../../../rules/steps-flow";
import { STEPS_USUAL_MINUTES, STEPS_USUAL_RESTS } from "../../../rules/steps-rules";
import { StepPage } from "../StepPage";
import { texts } from "../source";
import { errorOf, usePart, useStep } from "../step";
import { Duration } from "./Duration";

const usual = STEPS_USUAL_MINUTES.map((minutes) => minutes * 60);

/** The time of a Force part: its duration, or the rest between its sets, which gives it (ADR 0078). */
export function ForceTimeStep() {
  const step = useStep();
  const { at, change, next } = step;
  const part = usePart();
  // The rest chosen comes back when the duration was only looked at.
  const [rest, setRest] = useState(part.setRest ?? "90");
  const set = (changed: (part: StepsPart) => StepsPart) => change((now) => stepsWithPart(now, at.part, changed));
  const byRest = (setRest: string) => set((each) => ({ ...each, setRest }));
  const byDuration = (duration: string) => set(({ setRest: _, ...each }) => ({ ...each, duration }));
  const error = errorOf(step, "duration");
  return (
    <StepPage
      title={texts("Steps.Force.Time.Title")}
      onSubmit={() => next()}
      actions={
        <Button type="submit" look="primary">
          {texts("Steps.Continue")}
        </Button>
      }
    >
      <Segments
        name={texts("Steps.Force.Time")}
        options={[
          { value: "duration", text: texts("Steps.Duration.Total") },
          { value: "rest", text: texts("Steps.Force.Time.Rest") },
        ]}
        value={part.setRest === undefined ? "duration" : "rest"}
        onChange={(chosen) => (chosen === "rest" ? byRest(rest) : byDuration(part.duration))}
      />
      <div className="stack-sm">
        {part.setRest === undefined ? (
          <Duration
            label={texts("Steps.Duration")}
            value={Number(part.duration) * 60}
            onChange={(seconds) => byDuration(String(seconds / 60))}
            usual={usual}
            least={60}
            most={SESSION_INPUT_MAX_DURATION_SECONDS}
            whole
          />
        ) : (
          <Duration
            label={texts("Steps.Force.Time.Rest.Field")}
            minutesName={texts("Steps.Force.Time.Rest.Minutes")}
            secondsName={texts("Steps.Force.Time.Rest.Seconds")}
            value={Number(part.setRest)}
            onChange={(seconds) => {
              setRest(String(seconds));
              byRest(String(seconds));
            }}
            usual={STEPS_USUAL_RESTS}
            least={PART_MOVEMENT_MIN_REST_SECONDS}
            most={PART_MOVEMENT_MAX_REST_SECONDS}
          />
        )}
        <p className="hint">
          {texts(part.setRest === undefined ? "Steps.Force.Time.Duration.Hint" : "Steps.Force.Time.Rest.Hint")}
        </p>
      </div>
      {error && <ErrorMessage id="entry-duration-error">{error}</ErrorMessage>}
    </StepPage>
  );
}
