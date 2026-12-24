import { Button } from "../../../components/Button";
import { TextArea } from "../../../components/TextArea";
import { SESSION_PART_DESCRIPTION_MAX_LENGTH } from "../../../rules/session";
import { stepsWithPart } from "../../../rules/steps-flow";
import { stepsProblemOf } from "../../../rules/steps-rules";
import { stepsProblemSaid } from "../../../rules/steps-text";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, usePart, useStep } from "../step";

/** A part in the athlete's words: this page alone. */
export function TextStep() {
  const step = useStep();
  const { at, change, fail, next } = step;
  const part = usePart();
  return (
    <StepPage
      title={texts("Steps.Text.Title")}
      onSubmit={() => {
        const problem = stepsProblemOf(part);
        if (problem) fail({ field: "text", message: stepsProblemSaid(problem, words) });
        else next();
      }}
      actions={
        <Button type="submit" look="primary">
          {texts("Steps.Continue")}
        </Button>
      }
    >
      <TextArea
        label={texts("Steps.Text")}
        rows={6}
        maxLength={SESSION_PART_DESCRIPTION_MAX_LENGTH}
        value={part.text}
        onChange={(text) => change((now) => stepsWithPart(now, at.part, (each) => ({ ...each, text })))}
        error={errorOf(step, "text")}
      />
    </StepPage>
  );
}
