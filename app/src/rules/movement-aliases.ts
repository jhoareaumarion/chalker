import { dictionary, InvalidCatalogueError, list, optional, readSeedFile, record, text } from "./seed-file";
import { toLowerInvariant, trim } from "./strings";

// MovementAliases.cs (Chalker.Web): the other names of the movements, the French and English names a board uses.

/** An abbreviation with several meanings: the candidates and, for each, the words that make it the one meant. */
export interface Ambiguous {
  readonly movements: readonly string[];
  readonly context: Readonly<Record<string, readonly string[]>>;
}

/** By the name as a search compares it: without accents, spaces, hyphens or capitals. */
export interface MovementAliases {
  readonly byKey: ReadonlyMap<string, string>;
  readonly ambiguous: ReadonlyMap<string, Ambiguous>;
}

// `MovementChoices.SearchKey`, as components/searchKey.ts, which the rules cannot import.
const searchKey = (name: string) =>
  toLowerInvariant(
    Array.from(name.normalize("NFD"))
      .filter((c) => c !== "-" && trim(c) !== "" && !/\p{Mn}/u.test(c))
      .join(""),
  );

interface Entry {
  alias: string;
  movement: string | null;
  movements: string[] | null;
  context: Readonly<Record<string, string[]>> | null;
}

const fileReader = record<{ aliases: Entry[] }>({
  aliases: list(
    record<Entry>({
      alias: text,
      movement: optional(text),
      movements: optional(list(text)),
      context: optional(dictionary(list(text))),
    }),
  ),
});

/**
 * Reads the aliases. Also refuses what only a test of the site does: a target that is not in `movementNames`, written
 * as there.
 */
export function movementAliasesParse(json: string, movementNames: ReadonlySet<string>): MovementAliases {
  const invalid = (errors: readonly string[]) => new InvalidCatalogueError("alias", errors);
  const file = readSeedFile("alias", json, fileReader);
  if (file === null) throw invalid(["The file lists no alias."]);

  const errors: string[] = [];
  const byKey = new Map<string, string>();
  const ambiguous = new Map<string, Ambiguous>();
  for (const { alias, movement, movements, context } of file.aliases) {
    if ((movement === null) === (movements === null)) {
      errors.push(`'${alias}': an alias has either one movement or several.`);
    }
    const key = searchKey(alias);
    if (movement !== null) {
      if (byKey.has(key)) errors.push(`'${alias}': the alias is listed twice.`);
      byKey.set(key, movement);
    }
    if (movements !== null && movements.length > 1) {
      if (ambiguous.has(key)) errors.push(`'${alias}': the alias is listed twice.`);
      ambiguous.set(key, { movements, context: context ?? {} });
    }
    errors.push(
      ...[...(movement === null ? [] : [movement]), ...(movements ?? [])]
        .filter((target) => !movementNames.has(target))
        .map((target) => `'${alias}': unknown movement '${target}'.`),
    );
  }
  errors.push(
    ...[...byKey.keys()]
      .filter((key) => ambiguous.has(key))
      .map((key) => `'${key}': the name has both one movement and several.`),
  );

  if (errors.length > 0) throw invalid(errors);
  return { byKey, ambiguous };
}
