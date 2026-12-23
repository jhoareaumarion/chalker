import type { BenchmarkLine } from "./benchmark-catalogue";
import type { PrescriptionDifference } from "./benchmark-prescription";
import { Decimal } from "./decimal";
import type { Movements } from "./movement";
import type { QuantityUnit } from "./quantity";
import type { PartLine } from "./session";

// Pages/Sessions/PartText.cs, `Words` and `MarkedLine`: how the site says what a modified part changes. The French texts
// are the screens', by these keys.

/** The text of one difference, the resource `Diff.*` of the site; `movement` fills its slot, null for one without. */
export interface PartTextWords {
  readonly key:
    | "duration"
    | "timeCap"
    | "intervalSeconds"
    | "intervalCount"
    | "times"
    | "movement"
    | "sets"
    | "reps"
    | "load"
    | "quantity"
    | "added"
    | "removed";
  readonly movement: string | null;
}

export function partTextWords({ change, movement, unit }: PrescriptionDifference): PartTextWords {
  switch (change) {
    case "duration":
    case "timeCap":
    case "intervalSeconds":
    case "intervalCount":
    case "times":
      return { key: change, movement: null };
    case "quantity":
      return { key: unit === "kg" ? "load" : "quantity", movement: movement ?? "" };
    case "lineAdded":
      return { key: "added", movement: movement ?? "" };
    case "lineRemoved":
      return { key: "removed", movement: movement ?? "" };
    default:
      return { key: change, movement: movement ?? "" };
  }
}

/** What was prescribed, written after a line: `Was.Value`, `Was.Sets` and `Was.One` of the site. */
export type PartTextWas =
  | { readonly key: "value"; readonly value: string }
  | { readonly key: "sets"; readonly count: number }
  | { readonly key: "one"; readonly movement: string };

export interface PartTextMarkedLine {
  /** The line cut where it is marked as changed; together they make the line. */
  readonly pieces: readonly { readonly text: string; readonly changed: boolean }[];
  readonly was: readonly PartTextWas[];
}

/** `PartText.QuantityText`: "43 kg". */
export type QuantityText = (value: Decimal, unit: QuantityUnit) => string;

/**
 * The line of a part, as written by `PartText.Line`, with what it changes marked: the values that differ, or the whole
 * line when one is not found in it, is added, or has other sets or reps.
 */
export function partTextMarkedLine(
  line: string,
  sets: PartLine,
  movements: Movements,
  differences: readonly PrescriptionDifference[],
  prescribed: BenchmarkLine | null,
  quantityText: QuantityText,
): PartTextMarkedLine {
  let whole = false;
  const marks: string[] = [];
  const was: PartTextWas[] = [];
  for (const difference of differences) {
    switch (difference.change) {
      case "lineAdded":
        whole = true;
        break;
      case "sets":
      case "reps":
        whole = true;
        was.push(
          prescribed?.reps.every((r) => r !== null)
            ? { key: "value", value: prescribed.reps.join("-") }
            : { key: "sets", count: prescribed?.reps.length ?? 0 },
        );
        break;
      case "movement":
        marks.push(movements.get(sets[0].movementId)?.name ?? "");
        was.push({ key: "one", movement: difference.movement ?? "" });
        break;
      case "quantity": {
        const own = sets[0].quantities.find((q) => q.unit === difference.unit);
        if (own) marks.push(quantityText(own.value, own.unit));
        else whole = true;
        was.push({
          key: "value",
          value: quantityText(difference.prescribed ?? Decimal.of(0), difference.unit ?? "kg"),
        });
        break;
      }
    }
  }

  const found = [...new Set(marks.filter((m) => m !== ""))].sort((a, b) => b.length - a.length);
  const changed = whole || found.some((m) => !line.includes(m));
  // With a group in the expression, the marks are every other piece.
  const pieces =
    changed || found.length === 0
      ? [{ text: line, changed }]
      : line
          .split(new RegExp(`(${found.map(escapeRegExp).join("|")})`))
          .map((text, i) => ({ text, changed: i % 2 === 1 }))
          .filter((piece) => piece.text !== "");

  return { pieces, was: [...new Map(was.map((w) => [JSON.stringify(w), w])).values()] };
}

const escapeRegExp = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
