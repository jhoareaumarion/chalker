import { Button } from "../../components/Button";
import type { Rpe } from "../../components/RpeChip";
import { RpeField } from "../../components/RpeField";
import { StepPage } from "../entry/StepPage";
import { texts } from "../entry/source";
import type { Correction } from "./Correct";
import { correctTexts } from "./words";

/** The last page of « Valider » (#768), both of whose buttons save. */
export function CorrectRpe({ correction: { entry, saving, change, save } }: { correction: Correction }) {
  return (
    <StepPage
      eyebrow={correctTexts("Validate.Eyebrow.Rpe")}
      title={texts("Steps.Rpe.Title")}
      onSubmit={() => save()}
      actions={
        <>
          <Button disabled={saving} onClick={() => save({ ...entry, rpe: null })}>
            {correctTexts("Validate.NoRpe")}
          </Button>
          <Button type="submit" look="primary" icon="i-check" busy={saving}>
            {correctTexts("Edit.Save")}
          </Button>
        </>
      }
    >
      <RpeField
        optional
        titled
        value={entry.rpe as Rpe | null}
        onChange={(rpe) => change((now) => ({ ...now, rpe }))}
      />
    </StepPage>
  );
}
