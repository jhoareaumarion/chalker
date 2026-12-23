import type { Day } from "./days";
import { frenchDay } from "./french";

// Pages/Sessions/SessionDate.cs: a session has no title, its date and its time name it.

/** The day with a capital first letter, "Jeu. 3 déc. 2026"; with a time, "Jeudi 3 décembre 2026 · 18:30". */
export function sessionDateHeading(day: Day, format: string, time: string | null = null): string {
  const text = frenchDay(day, format);
  const heading = text.slice(0, 1).toUpperCase() + text.slice(1);
  return time === null ? heading : `${heading} · ${sessionDateTime(time)}`;
}

/** "18:30" of "18:30:00". */
export const sessionDateTime = (time: string) => time.slice(0, 5);
