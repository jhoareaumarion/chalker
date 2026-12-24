import type { MovementAliases } from "./movement-aliases";
import { type FoundGroup, type MovementChoices, movementChoicesSearchKey } from "./movement-choices";
import { MOVEMENT_NAME_MAX_LENGTH, MOVEMENT_NAME_MIN_LENGTH } from "./movement-rules";
import { trim } from "./strings";

// The choice of a movement: `Groups` and `SearchKeys` of Pages/Sessions/StepsFormModel.cs, and `filter` of steps.js.

const GROUPS = ["gymnastics", "weights", "cardio", "other"] as const;

export type StepsGroup = (typeof GROUPS)[number];

/** The movements by group, in order; a rest is not a movement of a round. */
export const stepsGroupsOf = ({ all }: MovementChoices) =>
  GROUPS.map((group) => ({ group, movements: all.filter((m) => m.group === group && !m.isRest) })).filter(
    ({ movements }) => movements.length > 0,
  ) satisfies readonly FoundGroup[];

/** What a search compares, by the id of the movement: its name and its other names, apart from one another. */
export function stepsSearchKeysOf(
  { all }: MovementChoices,
  { byKey, ambiguous }: MovementAliases,
): ReadonlyMap<string, string> {
  const others = new Map<string, string[]>();
  const add = (name: string, key: string) => others.set(name, [...(others.get(name) ?? []), key]);
  for (const [key, name] of byKey) add(name, key);
  for (const [key, { movements }] of ambiguous) for (const name of new Set(movements)) add(name, key);
  return new Map(
    all.map(({ id, name }) => [id, [movementChoicesSearchKey(name), ...(others.get(name) ?? [])].join("|")]),
  );
}

/** Whether a movement has every word of the search, in any order. */
export function stepsFinds(asked: string): (keys: string) => boolean {
  const words = asked.split(/\s+/).map(movementChoicesSearchKey).filter(Boolean);
  return (keys) => words.every((word) => keys.includes(word));
}

/** The name that a search gives to a new movement; null when it is too short or too long. */
export function stepsNewName(asked: string): string | null {
  const typed = trim(asked);
  const name = typed.charAt(0).toUpperCase() + typed.slice(1);
  return name.length < MOVEMENT_NAME_MIN_LENGTH || name.length > MOVEMENT_NAME_MAX_LENGTH ? null : name;
}
