import { frenchNumber } from "../../src/rules/french";
import type { PartTextMarkedLine, QuantityText } from "../../src/rules/part-text-differences";
import { quantityCode } from "../../src/rules/quantity";

// What the tests of the pages' rules give and write in the place of `PartText`.

/** `PartText.QuantityText`, ported with the rest of `PartText`. */
export const quantityText: QuantityText = (value, unit) => `${frenchNumber(value, "#,0.##")} ${quantityCode(unit)}`;

/** A marked line as the site writes it, each text by its key. */
export function markedHtml({ pieces, was }: PartTextMarkedLine): string {
  const line = pieces.map(({ text, changed }) => (changed ? `<span class="changed">${text}</span>` : text));
  const said = was.map((w) => {
    const text = w.key === "value" ? `Value(${w.value})` : w.key === "sets" ? `Sets(${w.count})` : `One(${w.movement})`;
    return ` <span class="was">Was.${text}</span>`;
  });
  return [...line, ...said].join("");
}
