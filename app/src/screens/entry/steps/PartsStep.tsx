import { ActionMenu } from "../../../components/ActionMenu";
import { Button } from "../../../components/Button";
import { ErrorMessage } from "../../../components/ErrorMessage";
import { SESSION_INPUT_MAX_PARTS } from "../../../rules/session-input";
import { newStepsEntry, stepsFirstOf, stepsWithPartMoved } from "../../../rules/steps-flow";
import { stepsOnlyRests } from "../../../rules/steps-rules";
import { stepsTitleOf } from "../../../rules/steps-text";
import { StepPage } from "../StepPage";
import { texts, words } from "../source";
import { errorOf, errorText, useStep } from "../step";
import { movesOf } from "./LineItem";
import { PartEntry } from "./PartEntry";
import { useMenuFocus } from "./useMenuFocus";

/** Every part entered, in order: each is corrected, moved or removed, and another one is added. */
export function PartsStep() {
  const step = useStep();
  const { entry, change, fail, go, next, restart } = step;
  const { parts } = entry;
  const { list, add, focusMenu } = useMenuFocus<HTMLOListElement>();
  const move = (p: number, by: -1 | 1) => {
    fail(null);
    change((now) => stepsWithPartMoved(now, p, by));
    focusMenu(p + by);
  };
  const remove = (p: number) => {
    const left = parts.toSpliced(p, 1);
    // With nothing left, the choice of a type starts again.
    if (left.length === 0) return restart({ ...entry, ...begun(entry.renfo) });
    fail(null);
    change((now) => ({ ...now, parts: now.parts.toSpliced(p, 1) }));
    focusMenu(Math.min(p, left.length - 1));
  };
  const error = errorOf(step, "parts");
  return (
    <StepPage
      title={texts("Steps.Parts.Title")}
      onSubmit={() => (stepsOnlyRests(parts) ? fail({ field: "parts", message: errorText("onlyRests") }) : next())}
      actions={
        <>
          {parts.length < SESSION_INPUT_MAX_PARTS && (
            <Button ref={add} icon="i-plus" onClick={() => go({ step: "type", part: parts.length })}>
              {texts("Add.Title")}
            </Button>
          )}
          <Button type="submit" look="primary">
            {texts("Steps.Continue")}
          </Button>
        </>
      }
    >
      <ol className="stack-sm" ref={list}>
        {parts.map((part, p) => (
          <PartEntry
            // biome-ignore lint/suspicious/noArrayIndexKey: two parts may be the same, and a card holds no state.
            key={p}
            part={part}
            onOpen={() => go(stepsFirstOf(entry, p, "parts"))}
            end={
              <ActionMenu
                name={texts("Movements.Actions", stepsTitleOf(part, words))}
                actions={movesOf(
                  p,
                  parts.length,
                  (by) => move(p, by),
                  () => remove(p),
                )}
              />
            }
          />
        ))}
      </ol>
      {error && (
        <div role="alert">
          <ErrorMessage id="entry-parts-error">{error}</ErrorMessage>
        </div>
      )}
    </StepPage>
  );
}

const begun = (renfo: boolean) => {
  const { parts, at } = newStepsEntry(renfo);
  return { parts, at };
};
