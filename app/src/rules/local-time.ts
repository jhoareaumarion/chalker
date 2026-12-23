/** A day, as "2026-12-23": two of them compare with `<` and `===`. */
export type Day = string;

/** The day and the time ("18:30:00") of an instant for an athlete, in the time zone of their profile (ADR 0043). */
export function localTime(instant: Date, zone: string): { day: Day; time: string } {
  const parts = new Intl.DateTimeFormat("en-GB", {
    timeZone: zone,
    calendar: "iso8601",
    numberingSystem: "latn",
    hourCycle: "h23",
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    hour: "2-digit",
    minute: "2-digit",
    second: "2-digit",
  }).formatToParts(instant);
  const part = (type: Intl.DateTimeFormatPartTypes) => parts.find((p) => p.type === type)?.value ?? "";
  return {
    day: `${part("year")}-${part("month")}-${part("day")}`,
    time: `${part("hour")}:${part("minute")}:${part("second")}`,
  };
}

/** The order of two days, or of two instants in UTC. */
export const compareText = (a: string, b: string) => (a < b ? -1 : a > b ? 1 : 0);
