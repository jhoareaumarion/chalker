import type { BookedEvent } from "../../rules/bookings";
import type { Day } from "../../rules/days";
import { frenchDay } from "../../rules/french";
import { sessionDateHeading } from "../../rules/session-date";
import bookingsFr from "../../texts/bookings.fr.json";
import { reader } from "../../texts/texts";
import { localOf } from "../apps/words";

export const texts = reader(bookingsFr);

/** « 8:30 » of "08:30:00". */
export const hourText = (time: string) => `${Number(time.slice(0, 2))}${time.slice(2, 5)}`;

/** « 8:30 – 10:00 ». */
export const timesText = ({ startsAt, endsAt }: BookedEvent) => texts("Times", hourText(startsAt), hourText(endsAt));

/** « Jeu. 31 déc. · 8:30 – 10:00 », or « Aujourd’hui · 8:30 – 10:00 ». */
export const whenText = (one: BookedEvent, today: Day) =>
  texts("When", one.day === today ? texts("Today") : sessionDateHeading(one.day, texts("Date")), timesText(one));

/** « 1 cours à venir : Open Gym - Mezzanine, jeu. 31 déc. à 8:30. » */
export function comingText(classes: readonly BookedEvent[]): string {
  const [next] = classes;
  if (!next) return texts("Coming.None");
  const said = [next.name, frenchDay(next.day, texts("Date")), hourText(next.startsAt)] as const;
  return classes.length === 1 ? texts("Coming.One", ...said) : texts("Coming.Many", String(classes.length), ...said);
}

/** « 18:42 », of the last reading. */
export const readTime = (readAt: string) => localOf(readAt).time.slice(0, 5);
