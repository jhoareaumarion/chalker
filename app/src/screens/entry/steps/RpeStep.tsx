import { Button } from "../../../components/Button";
import type { Rpe } from "../../../components/RpeChip";
import { RpeField } from "../../../components/RpeField";
import { StepPage } from "../StepPage";
import { texts } from "../source";
import { useStep } from "../step";

/** How hard the session was, which may be left out. */
export function RpeStep() {
  const { entry, change, next } = useStep();
  return (
    <StepPage
      eyebrow={texts("Steps.Rpe.Eyebrow")}
      title={texts("Steps.Rpe.Title")}
      onSubmit={() => next()}
      actions={
        <>
          <Button onClick={() => next({ ...entry, rpe: null })}>{texts("Steps.Rpe.Skip")}</Button>
          <Button type="submit" look="primary">
            {texts("Steps.Continue")}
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
