import { type Movement, movementIsSeeded } from "./movement";
import type { MovementAliases } from "./movement-aliases";
import { type MovementCatalogue, movementCatalogueFind, seedMovementDefaultUnit } from "./movement-catalogue";
import { MOVEMENT_CATALOGUE_GROUPS } from "./movement-catalogue-rules";
import type { QuantityUnit } from "./quantity";
import { compareText, toLowerInvariant, trim } from "./strings";

// Pages/Sessions/MovementChoices.cs: the movements as the entry of a session offers them, and the one that a name read on
// a whiteboard stands for.

export interface MovementChoice {
  readonly id: string;
  readonly name: string;
  readonly isLift: boolean;
  /** One of `MOVEMENT_CHOICES_GROUP_ORDER`. */
  readonly group: string;
  readonly defaultUnit: QuantityUnit | null;
  readonly implements: readonly string[] | null;
  readonly isRest: boolean;
  /** A movement of the seed that has no unit, so that its line asks for none. One an athlete added keeps the fields. */
  readonly noUnit: boolean;
}

/** A dumbbell or kettlebell movement, whose load can be a pair. */
export const movementChoiceIsBell = (movement: MovementChoice) =>
  movement.implements?.some((i) => i === "dumbbell" || i === "kettlebell") === true;

/** A barbell, dumbbell or kettlebell load is in kg; with a box too, the line also takes its height. */
export const movementChoiceLoadInKg = (movement: MovementChoice) =>
  (movement.isLift || movementChoiceIsBell(movement)) && !movement.implements?.includes("box");

/** Whether a line of the movement has reps: not a rest, a machine counted in calories, nor a hold in time. */
export const movementChoiceTakesReps = ({ isRest, defaultUnit }: MovementChoice) =>
  !isRest && defaultUnit !== "cal" && defaultUnit !== "second" && defaultUnit !== "minute";

/** The catalogue as offered: `newMovementChoices` makes one. */
export interface MovementChoices {
  /** By name. */
  readonly all: readonly MovementChoice[];
  readonly lifts: readonly MovementChoice[];
  readonly byId: ReadonlyMap<string, MovementChoice>;
}

export const MOVEMENT_CHOICES_OTHER = "other";

/** The groups in display order: those of the seed, then the movements athletes added. */
export const MOVEMENT_CHOICES_GROUP_ORDER: readonly string[] = [...MOVEMENT_CATALOGUE_GROUPS, MOVEMENT_CHOICES_OTHER];

/** What a movement an athlete adds looks like, before it has a name. */
export const MOVEMENT_CHOICES_ADDED: Omit<MovementChoice, "id"> = {
  name: "",
  isLift: false,
  group: MOVEMENT_CHOICES_OTHER,
  defaultUnit: null,
  implements: null,
  isRest: false,
  noUnit: false,
};

/** Every lift is in "weights"; another movement of the seed is in its group; any other is in "other". */
export function newMovementChoices(movements: Iterable<Movement>, catalogue: MovementCatalogue): MovementChoices {
  const all = [...movements]
    .sort((a, b) => compareText(a.nameKey, b.nameKey))
    .map((m): MovementChoice => {
      const seeded = movementIsSeeded(m) ? movementCatalogueFind(catalogue, m.nameKey) : null;
      const defaultUnit = (seeded && seedMovementDefaultUnit(seeded)) ?? (m.isLift ? "kg" : null);
      return {
        id: m.id,
        name: m.name,
        isLift: m.isLift,
        group: m.isLift ? "weights" : (seeded?.group ?? MOVEMENT_CHOICES_OTHER),
        defaultUnit,
        implements: seeded?.implements ?? null,
        isRest: seeded?.isRest ?? false,
        noUnit: seeded !== null && seedMovementDefaultUnit(seeded) === null && !seeded.isRest && !m.isLift,
      };
    });
  return { all, lifts: all.filter((m) => m.isLift), byId: new Map(all.map((m) => [m.id, m])) };
}

export const movementChoicesFind = (choices: MovementChoices, id: string | null): MovementChoice | null =>
  (id === null ? null : choices.byId.get(id)) ?? null;

export interface FoundGroup {
  readonly group: string;
  readonly movements: readonly MovementChoice[];
}

/** The movements whose name contains the search, ignoring case, accents, hyphens and spaces, by group; no empty group. */
export function movementChoicesSearch(choices: MovementChoices, query: string | null): readonly FoundGroup[] {
  const key = movementChoicesSearchKey(query ?? "");
  const found = choices.all.filter((m) => movementChoicesSearchKey(m.name).includes(key));
  return MOVEMENT_CHOICES_GROUP_ORDER.map((group) => ({
    group,
    movements: found.filter((m) => m.group === group),
  })).filter(({ movements }) => movements.length > 0);
}

/** A text as the search compares it: lower case, without accents, hyphens or spaces. */
export const movementChoicesSearchKey = (text: string) =>
  toLowerInvariant(
    text
      .normalize("NFD")
      .split("")
      .filter((c) => c !== "-" && trim(c) !== "" && !/\p{Mn}/u.test(c))
      .join(""),
  );

const named = (choices: MovementChoices, name: string) => {
  const key = movementChoicesSearchKey(name);
  return choices.all.find((m) => movementChoicesSearchKey(m.name) === key) ?? null;
};

/** The movement a name written on a board stands for: its own name, then an alias, with or without a plural. */
export function movementMatcherFind(
  name: string,
  choices: MovementChoices,
  aliases: MovementAliases,
): MovementChoice | null {
  const written = trim(name);
  const singular = written.length > 3 && /[sS]$/.test(written) ? [written.slice(0, -1)] : [];
  for (const candidate of [written, ...singular]) {
    const target = aliases.byKey.get(movementChoicesSearchKey(candidate));
    const found = named(choices, candidate) ?? (target === undefined ? null : named(choices, target));
    if (found) return found;
  }
  return null;
}

/**
 * The movement a name stands for, or the movements it may stand for. One with several meanings is told by the words of
 * `context`, the text of the block and its movements, when exactly one meaning has a word in it; else each is offered.
 */
export function movementMatcherResolve(
  name: string,
  context: string,
  choices: MovementChoices,
  aliases: MovementAliases,
): { readonly choice: MovementChoice | null; readonly options: readonly MovementChoice[] } {
  const found = movementMatcherFind(name, choices, aliases);
  if (found) return { choice: found, options: [] };
  const meanings = aliases.ambiguous.get(movementChoicesSearchKey(name));
  if (!meanings) return { choice: null, options: [] };
  const options = meanings.movements.map((n) => named(choices, n)).filter((m) => m !== null);
  const text = movementChoicesSearchKey(context);
  const [hit, ...others] = options.filter((o) =>
    (Object.hasOwn(meanings.context, o.name) ? (meanings.context[o.name] ?? []) : []).some((word) =>
      text.includes(movementChoicesSearchKey(word)),
    ),
  );
  return hit && others.length === 0 ? { choice: hit, options: [] } : { choice: null, options };
}
