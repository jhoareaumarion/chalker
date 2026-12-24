import { Button } from "../../components/Button";
import { Computed } from "../../components/Computed";
import { DurationWheel } from "../../components/DurationWheel";
import { Stepper } from "../../components/Stepper";
import { PART_MOVEMENT_MAX_INTERVAL_SECONDS, PART_MOVEMENT_MIN_INTERVAL_SECONDS } from "../../rules/session-rules";
import { stepsWithPart } from "../../rules/steps-flow";
import { StepPage } from "../entry/StepPage";
import { errorText } from "../entry/step";
import type { Correction } from "./Correct";
import { correctTexts } from "./words";

/** `data-most` of the field on the site. */
const MOST_INTERVALS = 120;

const clock = (seconds: number) => `${Math.trunc(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;

/** The intervals of an EMOM that is not one minute after another (#770). */
export function CorrectEvery({ correction: { entry, place, error, change, fail, home } }: { correction: Correction }) {
  const part = entry.parts[place.part];
  if (!part) return null;
  const set = (more: { every?: string; count?: string }) =>
    change((now) => stepsWithPart(now, place.part, (each) => ({ ...each, ...more })));
  const count = /^[0-9]+$/.test(part.count) ? Number(part.count) : 0;
  return (
    <StepPage
      title={correctTexts("Steps.Duration.Title")}
      onSubmit={() =>
        count >= 1 && count <= MOST_INTERVALS
          ? home()
          : fail({ field: "times", message: errorText("intervalCountInvalid") })
      }
      actions={
        <Button type="submit" look="primary">
          {correctTexts("Edit.Ok")}
        </Button>
      }
    >
      <div className="stack-sm">
        <p className="label">{correctTexts("Field.IntervalSeconds")}</p>
        <DurationWheel
          name={correctTexts("Field.IntervalSeconds")}
          minutesName={correctTexts("Edit.Every.Minutes")}
          secondsName={correctTexts("Edit.Every.Seconds")}
          value={Number(part.every)}
          onChange={(seconds) => set({ every: String(seconds) })}
          least={PART_MOVEMENT_MIN_INTERVAL_SECONDS}
          most={PART_MOVEMENT_MAX_INTERVAL_SECONDS}
        />
      </div>
      <Stepper
        label={correctTexts("Field.IntervalCount")}
        less={correctTexts("Edit.Every.Less")}
        more={correctTexts("Edit.Every.More")}
        min={1}
        max={MOST_INTERVALS}
        value={part.count}
        onChange={(typed) => set({ count: typed.trim() })}
        error={error?.field === "times" ? error.message : undefined}
      />
      <Computed label={correctTexts("Steps.Duration.Total")}>{clock(Number(part.every) * count)}</Computed>
    </StepPage>
  );
}
