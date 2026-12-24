import { athleteDefaultFor } from "../../../rules/athlete";
import { movementChoicesFind } from "../../../rules/movement-choices";
import { NEW_MOVEMENT_PREFIX } from "../../../rules/new-session";
import { type StepsMovement, stepsFormModelLoadOf } from "../../../rules/steps-form-model";
import { stepsStartLoad } from "../../../rules/steps-rules";
import type { EntrySource } from "../source";

/** The movement that a page was opened to add, « new:Sandbag carry » included, and the load it starts with. */
export function chosenMovement(
  { choices, athlete }: EntrySource,
  id: string,
): { readonly movement: StepsMovement; readonly start: string } {
  const name = id.startsWith(NEW_MOVEMENT_PREFIX) ? id.slice(NEW_MOVEMENT_PREFIX.length) : "";
  const unknown = { id, name, defaultUnit: null, implements: null, isRest: false };
  const movement = movementChoicesFind(choices, id) ?? unknown;
  const load = stepsFormModelLoadOf(movement) ?? "";
  return { movement, start: stepsStartLoad(load, (kind) => athleteDefaultFor(athlete, kind), athlete.sex) };
}
