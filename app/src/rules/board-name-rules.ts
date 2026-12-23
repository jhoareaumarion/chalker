import { flag, InvalidCatalogueError, list, readSeedFile, record, text } from "./seed-file";
import { trim } from "./strings";

// BoardNameRules.cs (Chalker.Web): what reduces a movement name read from a board to the movement alone. Reading and
// checking the file only: the cleaning comes with the reading of a photo.

/** Regular expressions, matched ignoring case. */
export interface BoardNameRules {
  /** Removed at the start of a name. */
  readonly leading: readonly RegExp[];
  /** Removed anywhere. */
  readonly remove: readonly RegExp[];
  readonly trailingParentheses: boolean;
}

interface RulesFile {
  leadingPatterns: string[];
  removePatterns: string[];
  trailingParentheses: boolean;
}

const fileReader = record<RulesFile>({
  leadingPatterns: list(text),
  removePatterns: list(text),
  trailingParentheses: flag,
});

/** Reads the rules; a pattern that is empty, does not compile or matches the empty text is refused. */
export function boardNameRulesParse(json: string): BoardNameRules {
  const invalid = (errors: readonly string[]) => new InvalidCatalogueError("board name rule", errors);
  const file = readSeedFile("board name rule", json, fileReader);
  if (file === null) throw invalid(["The file has no rule."]);

  const errors: string[] = [];
  const compile = (patterns: readonly string[], before: string, after: string, flags: string) =>
    patterns.flatMap((pattern) => {
      if (trim(pattern) === "") {
        errors.push("A board name rule is empty.");
        return [];
      }
      try {
        const regex = new RegExp(before + pattern + after, flags);
        // Not `regex.test`, which moves the start of a global expression.
        if ("".search(regex) === 0) errors.push(`The board name rule '${pattern}' matches the empty text.`);
        return [regex];
      } catch {
        errors.push(`The board name rule '${pattern}' is not a valid pattern.`);
        return [];
      }
    });
  const leading = compile(file.leadingPatterns, "^\\s*(?:", ")\\s*", "iu");
  const remove = compile(file.removePatterns, "(?:", ")", "giu");

  if (errors.length > 0) throw invalid(errors);
  return { leading, remove, trailingParentheses: file.trailingParentheses };
}
