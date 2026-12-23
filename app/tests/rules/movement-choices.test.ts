import aliasesFile from "../../../seed/movement-aliases.json?raw";
import type { Movement } from "../../src/rules/movement";
import { movementAliasesParse } from "../../src/rules/movement-aliases";
import {
  MOVEMENT_CHOICES_ADDED,
  MOVEMENT_CHOICES_GROUP_ORDER,
  movementChoiceIsBell,
  movementChoiceLoadInKg,
  movementChoicesFind,
  movementChoicesSearch,
  movementChoicesSearchKey,
  movementChoiceTakesReps,
  movementMatcherResolve,
  newMovementChoices,
} from "../../src/rules/movement-choices";
import type { QuantityUnit } from "../../src/rules/quantity";
import { compare } from "../comparison/compare";
import { movementCatalogue, movements } from "../comparison/made-up";

const choices = newMovementChoices(movements.values(), movementCatalogue);
const aliases = movementAliasesParse(aliasesFile, new Set(movementCatalogue.all.map((m) => m.name)));
const names = (found: readonly { name: string }[]) => found.map((m) => m.name);

type Input =
  | { find: string }
  | { movement: Movement }
  | { unit: QuantityUnit }
  | { query: string | null }
  | { text: string }
  | { name: string; context: string }
  | Record<never, never>;

compare("movements-to-choose", (input: Input) => {
  if ("find" in input) {
    const choice = movementChoicesFind(choices, input.find);
    return (
      choice && {
        choice,
        isBell: movementChoiceIsBell(choice),
        loadInKg: movementChoiceLoadInKg(choice),
        takesReps: movementChoiceTakesReps(choice),
      }
    );
  }
  if ("movement" in input) return { choice: newMovementChoices([input.movement], movementCatalogue).all[0] };
  if ("unit" in input) {
    const { unit: defaultUnit } = input;
    return { takesReps: movementChoiceTakesReps({ ...MOVEMENT_CHOICES_ADDED, id: "", defaultUnit }) };
  }
  if ("query" in input) {
    const groups = movementChoicesSearch(choices, input.query);
    return { groups: groups.map((g) => ({ group: g.group, movements: names(g.movements) })) };
  }
  if ("text" in input) return { key: movementChoicesSearchKey(input.text) };
  if ("name" in input) {
    const { choice, options } = movementMatcherResolve(input.name, input.context, choices, aliases);
    return { choice: choice?.name ?? null, options: names(options) };
  }
  return { all: names(choices.all), lifts: names(choices.lifts), groupOrder: MOVEMENT_CHOICES_GROUP_ORDER };
});
