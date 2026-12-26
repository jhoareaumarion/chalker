import type { Progress as Step } from "../../backup/phone";
import { megabytes, texts } from "../../backup/words";
import { Card } from "../../components/Card";
import { Count } from "../../components/Count";
import { ProgressBar } from "../../components/ProgressBar";

/** The backup that is being made. */
export function Progress({ step, note }: { step: Step; note?: string }) {
  const { done, total } = megabytes(step);
  const known = step.total > 0;
  return (
    <Card gap="sm">
      <div className="title-row">
        <p>
          <strong>{texts("Running")}</strong>
        </p>
        {known && <Count>{texts("Running.Count", done, total)}</Count>}
      </div>
      {known ? (
        <ProgressBar value={step.done} max={step.total} name={texts("Running.Name", done, total)} />
      ) : (
        <progress className="progress-bar" aria-label={texts("Running.Preparing")} />
      )}
      {note && <p className="muted small">{note}</p>}
    </Card>
  );
}
