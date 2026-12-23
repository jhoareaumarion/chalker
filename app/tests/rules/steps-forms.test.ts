import { newMovementChoices } from "../../src/rules/movement-choices";
import type { Session } from "../../src/rules/session";
import { partFormToFields } from "../../src/rules/session-form";
import { sessionInputValidate } from "../../src/rules/session-input";
import { sessionStepsOf } from "../../src/rules/session-steps";
import { stepsPartForms } from "../../src/rules/steps-rules";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movementCatalogue, movements, newId } from "../comparison/made-up";

const choices = newMovementChoices(movements.values(), movementCatalogue);

compare("steps-forms", ({ session, positions }: { session: Session; positions: number[] }) => {
  const kept = { ...session, parts: session.parts.filter((part) => positions.includes(part.position)) };
  const steps = sessionStepsOf(kept, {
    movement: (id) => choices.byId.get(id) ?? null,
    figure: () => "",
    max: () => ({ max: "", estimated: false }),
    attempt: (part) => part.benchmarkKey,
  });
  if (!steps) throw new Error("A movement is missing");
  const at = `${session.performedOn}T${session.performedAt}`;
  const parts = stepsPartForms(steps, session.isPlanned).map((form) => partFormToFields(form, choices));
  const planned = session.isPlanned;
  const { value, errors } = sessionInputValidate(
    at,
    session.notes,
    parts,
    at,
    planned,
    false,
    benchmarkCatalogue,
    newId,
  );
  return { value: value && { ...value, parts: value.parts.map((part) => ({ ...part, id: null })) }, errors };
});
