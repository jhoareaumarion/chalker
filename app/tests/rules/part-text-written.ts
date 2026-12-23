import type { PartText } from "../../src/rules/part-text";
import type { PartTextMarkedLine } from "../../src/rules/part-text-differences";
import { benchmarkCatalogue, movementCatalogue, skillCatalogue } from "../comparison/made-up";

// How the subjects write the texts of the site: a key, followed by its values.

/** A marked line as the site writes it, each text by its key. */
export function markedHtml({ pieces, was }: PartTextMarkedLine): string {
  const line = pieces.map(({ text, changed }) => (changed ? `<span class="changed">${text}</span>` : text));
  const said = was.map((w) => {
    const text = w.key === "value" ? `Value(${w.value})` : w.key === "sets" ? `Sets(${w.count})` : `One(${w.movement})`;
    return ` <span class="was">Was.${text}</span>`;
  });
  return [...line, ...said].join("");
}

const keyed = (key: string, ...slots: string[]) => (slots.length === 0 ? key : `${key}(${slots.join("|")})`);

/** The `PartText` of those subjects. */
export const keyedPartText: PartText = {
  text: keyed,
  skillsetName: (skillset) => skillset,
  warmupEnabled: true,
  skills: skillCatalogue,
  benchmarks: benchmarkCatalogue,
  movements: movementCatalogue,
};
