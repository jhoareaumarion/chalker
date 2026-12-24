import { Button } from "../../../components/Button";
import { PART_MOVEMENT_MAX_REST_SECONDS, PART_MOVEMENT_MIN_REST_SECONDS } from "../../../rules/session-rules";
import { stepsWithPart } from "../../../rules/steps-flow";
import { STEPS_USUAL_RESTS } from "../../../rules/steps-rules";
import { StepPage } from "../StepPage";
import { texts } from "../source";
import { usePart, useStep } from "../step";
import { Duration } from "./Duration";

/** A rest between two parts: this page alone. */
export function RestStep() {
  const { entry, at, change, next } = useStep();
  const part = usePart();
  return (
    <StepPage
      title={texts("Steps.Rest.Title")}
      onSubmit={() => next(stepsWithPart(entry, at.part, (each) => ({ ...each, given: true })))}
      actions={
        <Button type="submit" look="primary">
          {texts("Steps.Continue")}
        </Button>
      }
    >
      <div className="stack-sm">
        <Duration
          label={texts("Steps.Duration")}
          value={Number(part.rest)}
          onChange={(rest) => change((now) => stepsWithPart(now, at.part, (each) => ({ ...each, rest: String(rest) })))}
          usual={STEPS_USUAL_RESTS}
          least={PART_MOVEMENT_MIN_REST_SECONDS}
          most={PART_MOVEMENT_MAX_REST_SECONDS}
        />
        <p className="hint">{texts("Steps.Rest.Hint")}</p>
      </div>
    </StepPage>
  );
}
