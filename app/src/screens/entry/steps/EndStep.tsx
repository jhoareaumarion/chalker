import { Button } from "../../../components/Button";
import { DateTimeField } from "../../../components/DateTimeField";
import { stepsFirstOf, stepsScoreField } from "../../../rules/steps-flow";
import { stepsCheckScore, stepsCountsOf, stepsIsScored } from "../../../rules/steps-rules";
import { stepsScoreSaid } from "../../../rules/steps-text";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, errorText, useStep } from "../step";
import { PartEntry } from "./PartEntry";
import { ScoreFields } from "./ScoreFields";

/** The date, which plans the session when it is to come, and the score of each part done. */
export function EndStep() {
  const step = useStep();
  const { entry, ahead, performed, change, fail, go, next, end } = step;
  const { parts, title } = entry;
  // With no part that has a score to give, the page asks the date only.
  const dateOnly = ahead || !parts.some(stepsIsScored);
  const check = () => {
    if (performed === "") return fail({ field: "date", message: errorText("dateRequired") });
    if (!ahead) {
      for (const [p, part] of parts.entries()) {
        const wrong = stepsCheckScore(part);
        if (!wrong) continue;
        const { code, line } = wrong;
        const message =
          line === null
            ? errorText(code)
            : texts("LastRound.Error", part.lines[line]?.name ?? "", String(stepsCountsOf(part)[line] ?? 0));
        return fail({ field: stepsScoreField(part, p, code), message, line });
      }
    }
    next();
  };
  return (
    <StepPage
      title={end ? end.title(dateOnly) : texts(dateOnly ? "Steps.End.Title.Ahead" : "Steps.End.Title")}
      onSubmit={check}
      actions={
        <Button type="submit" look="primary">
          {end?.submit ?? texts(ahead && entry.onSummary ? "Edit.Ok" : "Steps.Continue")}
        </Button>
      }
    >
      {/* What was chosen, above the date where such an entry begins. */}
      {title !== null && !entry.onSummary && (
        <ol className="stack-sm">
          {parts.map((part, p) => (
            // biome-ignore lint/suspicious/noArrayIndexKey: two parts may be the same.
            <PartEntry key={p} part={part} onOpen={() => go(stepsFirstOf(entry, p, "end"))} />
          ))}
        </ol>
      )}
      <DateTimeField
        label={texts("Field.Date")}
        hint={end && !end.hint ? undefined : texts("Steps.End.Date.Hint")}
        value={performed}
        onChange={(date) => change((now) => ({ ...now, date }))}
        error={errorOf(step, "date")}
      />
      {ahead ? (
        <p className="muted">{texts("Field.ScoreLater")}</p>
      ) : (
        <div className="stack">
          {/* biome-ignore lint/suspicious/noArrayIndexKey: two parts may be the same. */}
          {parts.map((part, p) => stepsIsScored(part) && <ScoreFields key={p} p={p} />)}
        </div>
      )}
      {end?.after}
    </StepPage>
  );
}

/** « 7t + 3 », for the fields and for the summary. */
export const scoreOf = (part: Parameters<typeof stepsScoreSaid>[0]) => stepsScoreSaid(part, words);
