import type { Day } from "../../rules/days";
import type { Decimal } from "../../rules/decimal";
import { frenchDay, frenchNumber } from "../../rules/french";
import profileFr from "../../texts/profile.fr.json";
import { reader } from "../../texts/texts";

export const texts = reader(profileFr);

/** « 74,5 », « 75 », « 74,52 » for a received weight: MeasureField.Kg. */
export const kg = (value: Decimal | null) => (value ? frenchNumber(value, "0.##") : "");

/** « 4 déc. 2026 ». */
export const shortDay = (day: Day) => frenchDay(day, "d MMM yyyy");

/** « 4 décembre 2026 ». */
export const longDay = (day: Day) => frenchDay(day, "d MMMM yyyy");

/** « 18:30 » of the time on the clock of a weight; empty without one. */
export const clockTime = (time: string | null) => time?.slice(0, 5) ?? "";
