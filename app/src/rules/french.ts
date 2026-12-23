import { type Day, dayOfWeek } from "./days";
import type { Decimal } from "./decimal";

// Numbers and days as the site writes them: ToString with a format of C#, in French. The names and the spaces are those
// of .NET, written here because the ones of a phone change with its version.

/** The format of the C#, by its text: the fewest and the most decimals, and whether the thousands are apart. */
const NUMBERS = {
  "0.##": { least: 0, most: 2, apart: false },
  "#,0.##": { least: 0, most: 2, apart: true },
  "0": { least: 0, most: 0, apart: false },
  N0: { least: 0, most: 0, apart: true },
  "0.0": { least: 1, most: 1, apart: false },
  "0.00": { least: 2, most: 2, apart: false },
} as const;

/** `value.ToString(format)` on a decimal: "1234,5", or "1 234,5" with a narrow no-break space. */
export function frenchNumber(value: Decimal, format: keyof typeof NUMBERS): string {
  const { least, most, apart } = NUMBERS[format];
  const [whole = "", decimals = ""] = value.round(most, "awayFromZero").toString().split(".");
  const thousands = apart ? whole.replace(/\B(?=(\d{3})+$)/g, "\u202f") : whole;
  const shown = decimals.padEnd(least, "0");
  return shown === "" ? thousands : `${thousands},${shown}`;
}

const DAYS = ["dimanche", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi"];

const MONTHS = [
  ["janvier", "janv."],
  ["février", "févr."],
  ["mars", "mars"],
  ["avril", "avr."],
  ["mai", "mai"],
  ["juin", "juin"],
  ["juillet", "juil."],
  ["août", "août"],
  ["septembre", "sept."],
  ["octobre", "oct."],
  ["novembre", "nov."],
  ["décembre", "déc."],
] as const;

/** `day.ToString(format)`, for a format made of `dddd`, `ddd`, `d`, `MMMM`, `MMM`, `yyyy` and spaces: "lun. 1 janv.". */
export function frenchDay(day: Day, format: string): string {
  const name = DAYS[dayOfWeek(day)] ?? "";
  const [month, shortMonth] = MONTHS[Number(day.slice(5, 7)) - 1] ?? ["", ""];
  const parts: Record<string, string> = {
    dddd: name,
    ddd: `${name.slice(0, 3)}.`,
    d: String(Number(day.slice(8))),
    "%d": String(Number(day.slice(8))),
    MMMM: month,
    MMM: shortMonth,
    yyyy: day.slice(0, 4),
  };
  return format.replace(/[^ ]+/g, (part) => {
    const text = parts[part];
    if (text === undefined) throw new RangeError(`"${part}" is not a part of a day`);
    return text;
  });
}
