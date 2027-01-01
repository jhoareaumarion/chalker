import { Button } from "../../../components/Button";
import { Check } from "../../../components/Check";
import { ErrorMessage } from "../../../components/ErrorMessage";
import { Stepper } from "../../../components/Stepper";
import { SESSION_PART_MAX_TIMES } from "../../../rules/session";
import { SESSION_INPUT_MAX_DURATION_SECONDS } from "../../../rules/session-input";
import type { StepsPart } from "../../../rules/session-steps";
import { stepsWithPart } from "../../../rules/steps-flow";
import { STEPS_USUAL_MINUTES, stepsTimesAreWrong } from "../../../rules/steps-rules";
import { StepPage } from "../StepPage";
import { texts } from "../source";
import { errorOf, errorText, usePart, useStep } from "../step";
import { Duration } from "./Duration";
import { ForceTimeStep } from "./ForceTimeStep";

const usual = STEPS_USUAL_MINUTES.map((minutes) => minutes * 60);

/** The duration of a part, with what goes with it. */
export const TimeStep = () => (usePart().type === "strength" ? <ForceTimeStep /> : <PartTime />);

/** Or the time cap of a For Time. */
function PartTime() {
  const step = useStep();
  const { entry, at, change, fail, next } = step;
  const part = usePart();
  const forTime = part.type === "for_time";
  // Without a cap, « Pas de time cap » is the main button, the one of Enter too, and the other says the cap it would set.
  const uncapped = forTime && !part.withCap;
  // A benchmark has no buy-in, and its For Time may have been done several times.
  const counted = part.type === "amrap" || (forTime && part.attempt !== null);
  const set = (more: Partial<StepsPart>) =>
    change((now) => stepsWithPart(now, at.part, (each) => ({ ...each, ...more })));
  const durationError = errorOf(step, "duration");
  const go = (withCap: boolean) => {
    if (counted && stepsTimesAreWrong(part.times)) {
      return fail({ field: "times", message: errorText("timesInvalid") });
    }
    next(forTime ? stepsWithPart(entry, at.part, (each) => ({ ...each, withCap })) : entry);
  };
  return (
    <StepPage
      title={texts(forTime ? "Steps.Cap.Title" : "Steps.Duration.Title")}
      onSubmit={() => go(!uncapped)}
      actions={
        <>
          {forTime && (
            <Button
              type={uncapped ? "submit" : "button"}
              look={uncapped ? "primary" : undefined}
              onClick={
                uncapped
                  ? undefined
                  : () => next(stepsWithPart(entry, at.part, (each) => ({ ...each, withCap: false })))
              }
            >
              {texts("Steps.Cap.None")}
            </Button>
          )}
          <Button
            type={uncapped ? "button" : "submit"}
            look={uncapped ? undefined : "primary"}
            onClick={uncapped ? () => go(true) : undefined}
          >
            {uncapped ? texts("Steps.Cap.Of", part.cap) : texts("Steps.Continue")}
          </Button>
        </>
      }
    >
      <Duration
        label={texts(forTime ? "Field.Cap" : part.type === "emom" ? "Steps.Duration.Total" : "Steps.Duration")}
        minutesName={texts(forTime ? "Steps.Cap.Minutes" : "Steps.Duration.Minutes")}
        value={Number(forTime ? part.cap : part.duration) * 60}
        onChange={(seconds) => {
          const minutes = String(seconds / 60);
          // Another duration chosen for a For Time without a cap gives it one.
          set(forTime ? { cap: minutes, withCap: true } : { duration: minutes });
        }}
        usual={usual}
        least={60}
        most={SESSION_INPUT_MAX_DURATION_SECONDS}
        whole
      />
      {durationError && <ErrorMessage id="entry-duration-error">{durationError}</ErrorMessage>}
      {counted && (
        <Stepper
          label={texts("Field.Times")}
          less={texts("Field.Times.Less")}
          more={texts("Field.Times.More")}
          unit={texts("Steps.Times.Unit")}
          min={1}
          max={SESSION_PART_MAX_TIMES}
          value={part.times}
          onChange={(times) => set({ times: times.trim() })}
          error={errorOf(step, "times")}
        />
      )}
      {part.type === "amrap" && part.attempt === null && (
        <Check checked={part.withBuyIn} onChange={(withBuyIn) => set({ withBuyIn })}>
          {texts("Steps.BuyIn.Start")}
        </Check>
      )}
    </StepPage>
  );
}
