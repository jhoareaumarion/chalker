import type { Day } from "../../rules/days";
import type { Decimal } from "../../rules/decimal";
import { frenchDay, frenchNumber } from "../../rules/french";
import type { PrSourcePart, PrSourceSet } from "../../rules/prs-to-attempt";
import prsFr from "../../texts/prs.fr.json";
import { reader } from "../../texts/texts";

// The words of the pages of « Haltéro », and its numbers and days as the site writes them.

export const texts = reader(prsFr);

export const amount = (kg: Decimal) => frenchNumber(kg, "0.##");
export const load = (kg: Decimal) => texts("Load", amount(kg));
export const weight = (kg: Decimal) => frenchNumber(kg, "0.0");
export const ratioText = (ratio: Decimal) => texts("Ratio", frenchNumber(ratio, "0.00"));

/** « 12 avr. 2026 ». */
export const shortDay = (day: Day) => frenchDay(day, "d MMM yyyy");

/** « 12/04/2026 ». */
export const numericDay = (day: Day) => `${day.slice(8)}/${day.slice(5, 7)}/${day.slice(0, 4)}`;

const PARTS = {
  amrap: "Try.Part.Amrap",
  forTime: "Try.Part.ForTime",
  emom: "Try.Part.Emom",
  renfo: "Try.Part.Renfo",
  force: "Try.Part.Force",
} as const satisfies Record<PrSourcePart, keyof typeof prsFr>;

export const partName = (part: PrSourcePart) => texts(PARTS[part]);

/** « 21 déc. », the day of the set an estimate comes from. */
export const sourceDay = (day: Day) => frenchDay(day, texts("Try.Date"));

/** « D’après 5 × 95 kg, For Time du 21 déc. ». */
export const sourceText = ({ reps, loadKg, part, on }: PrSourceSet) =>
  texts("Try.Source", String(reps), amount(loadKg), partName(part), sourceDay(on));

export const repsName = (reps: number) => `${reps}RM`;
