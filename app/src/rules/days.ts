// DateOnly of C#, and the weeks of the app.

/** A day, as "2026-12-23": two of them compare with `<` and `===`. */
export type Day = string;

const DAY_MS = 86_400_000;

/** The `DayNumber` of 1970-01-01. */
const EPOCH = 719_162;

/** `day.DayNumber`: the difference of two of them is a number of days. */
export const dayNumber = (day: Day) => Date.parse(`${day}T00:00:00Z`) / DAY_MS + EPOCH;

/** `day.AddDays(days)`. */
export const addDays = (day: Day, days: number): Day =>
  new Date((dayNumber(day) - EPOCH + days) * DAY_MS).toISOString().slice(0, 10);

/** `day.DayOfWeek` as a number: 0 on a Sunday, 1 on a Monday. */
export const dayOfWeek = (day: Day) => (dayNumber(day) + 1) % 7;

/** The Monday of the week of a day: `Regularity.MondayOf`. */
export const mondayOf = (day: Day) => addDays(day, -((dayOfWeek(day) + 6) % 7));
