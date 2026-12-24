import { LENGTH, readRecoveryKey, typedSymbols } from "../backup/recovery-key";
import { Decimal } from "../rules/decimal";
import { frenchDay, frenchNumber } from "../rules/french";
import restoreFr from "../texts/restore.fr.json";
import { reader } from "../texts/texts";
import type { Summary } from "./lost";

export const texts = reader(restoreFr);

/** What is wrong with what was typed, before anything is downloaded; null for a key. */
export function keyError(typed: string): string | null {
  if (readRecoveryKey(typed)) return null;
  const off = typedSymbols(typed).length - LENGTH;
  if (off === 0) return texts("Key.Typo");
  const many = Math.abs(off);
  const name = off < 0 ? "Key.Short" : "Key.Long";
  return many === 1 ? texts(`${name}.One`, String(LENGTH)) : texts(`${name}.Other`, String(many), String(LENGTH));
}

const day = (last: string | null) => (last === null ? texts("Last.None") : frenchDay(last, "d MMM yyyy"));

/** « Séances 1 216 », « Dernière 23 déc. 2026 ». */
export const summaryLines = ({ sessions, last }: Summary) => [
  { term: texts("Sessions"), value: frenchNumber(Decimal.of(sessions), "N0") },
  { term: texts("Last"), value: day(last) },
];

/** How far the backup goes, by what it holds: its date is only what the homelab says. */
export const lastLine = (last: string | null) =>
  last === null ? [] : [{ term: texts("Restored.Last"), value: day(last) }];
