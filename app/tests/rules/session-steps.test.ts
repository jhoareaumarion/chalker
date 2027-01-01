import type { Session } from "../../src/rules/session";
import { sessionStepsOf } from "../../src/rules/session-steps";
import { type StepsMovement, stepsFormModelCountOf, stepsFormModelLoadOf } from "../../src/rules/steps-form-model";
import { compare } from "../comparison/compare";

interface Input {
  session: Session;
  /** The movements of the session that the athlete's catalogue has. */
  choices: (StepsMovement & { figure: string })[];
}

compare("session-steps", (input: Input | { kinds: StepsMovement[] }) => {
  if ("kinds" in input) {
    return input.kinds.map((kind) => ({ count: stepsFormModelCountOf(kind), load: stepsFormModelLoadOf(kind) }));
  }
  const { session, choices } = input;
  const steps = sessionStepsOf(session, {
    movement: (id) => choices.find((c) => c.id === id) ?? null,
    figure: (name) => choices.find((c) => c.name === name)?.figure ?? "neutral",
    max: ({ name }) => (name === "Deadlift" ? { max: "102.5", estimated: true } : { max: "", estimated: false }),
    attempt: (part) => part.benchmarkKey,
    asSite: true,
  });
  // What the form of the site posts for a part that is not touched: the app keeps the part itself.
  return steps?.map((part) => ({ ...part, fields: [] })) ?? null;
});
