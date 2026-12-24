import { useState } from "react";
import { Button } from "../../components/Button";
import { StepPage } from "../entry/StepPage";
import type { Correction } from "./Correct";
import { DurationPicker } from "./DurationPicker";
import { correctTexts } from "./words";

/** The duration of the session on a page of its own (#906): kept by its button, saved with the session. */
export function CorrectDuration({ correction }: { correction: Correction }) {
  const [minutes, setMinutes] = useState(correction.minutes ?? 60);
  return (
    <StepPage
      title={correctTexts("Duration.Title")}
      onSubmit={() => correction.setDuration(String(minutes))}
      actions={
        <Button type="submit" look="primary" icon="i-check">
          {correctTexts("Duration.Save")}
        </Button>
      }
    >
      <DurationPicker minutes={minutes} onChange={setMinutes} />
    </StepPage>
  );
}
