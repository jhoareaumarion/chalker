import { addDays, type Day, mondayOf } from "./days";
import { frenchDay } from "./french";
import { sessionDateHeading } from "./session-date";

// Pages/Sessions/SessionCalendar.cs and _Calendar.cshtml: the calendar over the list of the sessions.

/** What the calendar needs of a session, for all of them: its day, whether it is done, and its kinds of part. */
export interface CalendarSession {
  readonly id: string;
  readonly performedOn: Day;
  readonly planned: boolean;
  /** It has an AMRAP, a For Time or an EMOM. */
  readonly wod: boolean;
  readonly strength: boolean;
  readonly renfo: boolean;
}

export type CalendarSessionType = "wod" | "strength" | "renfo";

/** A day and its sessions, in the order of the list. */
export interface CalendarDay {
  readonly date: Day;
  readonly sessions: readonly CalendarSession[];
}

/** Seven days, Monday first. */
export interface CalendarWeek {
  readonly monday: Day;
  readonly days: readonly CalendarDay[];
}

export interface SessionCalendar {
  readonly weeks: readonly CalendarWeek[];
  /** The first day of each month, that of today included. */
  readonly months: readonly Day[];
}

/** Longer stretches without a session are left out, so that one far date does not fill the calendar. */
const MAX_EMPTY_MONTHS = 12;

/** `sessions` are all of the athlete's, in the order of the list. */
export function sessionCalendarBuild(sessions: readonly CalendarSession[], today: Day): SessionCalendar {
  const days = new Map<Day, CalendarSession[]>();
  for (const session of sessions) {
    const day = days.get(session.performedOn);
    if (day) day.push(session);
    else days.set(session.performedOn, [session]);
  }
  // A year at the edge of what a date can hold has no week to show.
  const shown = [...days.keys()].filter((day) => day >= "0002" && day < "9999").map(sessionCalendarMonthOf);
  const used = [...new Set([...shown, sessionCalendarMonthOf(today)])].sort();

  const months: Day[] = [];
  for (const month of used) {
    const last = months.at(-1);
    if (last !== undefined && month <= addMonths(last, MAX_EMPTY_MONTHS + 1)) {
      for (let empty = addMonths(last, 1); empty < month; empty = addMonths(empty, 1)) months.push(empty);
    }
    months.push(month);
  }

  const mondays = new Set<Day>();
  for (const month of months) {
    const next = addMonths(month, 1);
    for (let monday = mondayOf(month); monday < next; monday = addDays(monday, 7)) mondays.add(monday);
  }

  const dayOf = (date: Day): CalendarDay => ({ date, sessions: days.get(date) ?? [] });
  const weeks = [...mondays].map((monday) => ({
    monday,
    days: Array.from({ length: 7 }, (_, i) => dayOf(addDays(monday, i))),
  }));
  return { weeks, months };
}

/** The first day of the month of a day. */
export const sessionCalendarMonthOf = (day: Day): Day => `${day.slice(0, 7)}-01`;

/** `month.AddMonths(count)`, for the first day of a month. */
function addMonths(month: Day, count: number): Day {
  const months = Number(month.slice(0, 4)) * 12 + Number(month.slice(5, 7)) - 1 + count;
  const [year, at] = [Math.trunc(months / 12), months % 12];
  return `${String(year).padStart(4, "0")}-${String(at + 1).padStart(2, "0")}-01`;
}

/** The place, in `weeks`, of the week that shows a day: its own, or the next one there is. */
export function sessionCalendarWeekAt({ weeks }: SessionCalendar, day: Day): number {
  const at = weeks.findIndex(({ monday }) => addDays(monday, 6) >= day);
  return at < 0 ? weeks.length - 1 : at;
}

/** The place, in `months`, of the month that shows a day: its own, or the next one there is. */
export function sessionCalendarMonthAt({ months }: SessionCalendar, day: Day): number {
  const at = months.findIndex((month) => month >= sessionCalendarMonthOf(day));
  return at < 0 ? months.length - 1 : at;
}

/** Whether a day of the week is in the month that starts on `month`. */
export const calendarWeekTouches = ({ monday }: CalendarWeek, month: Day): boolean =>
  sessionCalendarMonthOf(monday) === month || sessionCalendarMonthOf(addDays(monday, 6)) === month;

/** The month of a week is that of its Thursday. */
export const calendarWeekMonth = ({ monday }: CalendarWeek): Day => sessionCalendarMonthOf(addDays(monday, 3));

/** The type a day names, only when it has a single session: the first of these that it holds. */
export function calendarDayType({ sessions }: CalendarDay): CalendarSessionType | null {
  const [only, ...others] = sessions;
  if (!only || others.length > 0) return null;
  return only.wod ? "wod" : only.strength ? "strength" : only.renfo ? "renfo" : null;
}

/** The ends of a week as its heading says them, « 7 » and « 13 déc. »: the text between them is the screen's. */
export function calendarWeekEnds({ monday }: CalendarWeek, today: Day): { readonly from: string; readonly to: string } {
  const sunday = addDays(monday, 6);
  return {
    from: frenchDay(monday, monday.slice(5, 7) === sunday.slice(5, 7) ? "%d" : "d MMM"),
    to: frenchDay(sunday, sunday.slice(0, 4) === today.slice(0, 4) ? "d MMM" : "d MMM yyyy"),
  };
}

/** « Déc. 2026 ». */
export const calendarMonthName = (month: Day): string => sessionDateHeading(month, "MMM yyyy");

/** « lundi 7 décembre 2026 ». */
export const calendarDayName = (day: Day): string => frenchDay(day, "dddd d MMMM yyyy");

/** Which part of the calendar is on screen, and how it moves: sessions.js. */
export interface CalendarPlace {
  readonly view: "week" | "month";
  /** The Monday of the week, and the first day of the month. Each follows the other. */
  readonly week: Day;
  readonly month: Day;
}

const weekOf = ({ weeks }: SessionCalendar, place: CalendarPlace) => weeks.findIndex((w) => w.monday === place.week);

/** The weeks on screen: one, or those of the month. */
export const calendarPlaceWeeks = ({ weeks }: SessionCalendar, { view, week, month }: CalendarPlace) =>
  weeks.filter((w) => (view === "month" ? calendarWeekTouches(w, month) : w.monday === week));

/** The calendar on the week and the month of a day. */
export function calendarPlaceAt(calendar: SessionCalendar, view: CalendarPlace["view"], day: Day): CalendarPlace {
  const week = calendar.weeks[sessionCalendarWeekAt(calendar, day)]?.monday ?? mondayOf(day);
  const month = calendar.months[sessionCalendarMonthAt(calendar, day)] ?? sessionCalendarMonthOf(day);
  return { view, week, month };
}

/** One week or one month before (-1) or after (1); null at the first and at the last one. */
export function calendarPlaceStep(calendar: SessionCalendar, place: CalendarPlace, step: -1 | 1): CalendarPlace | null {
  if (place.view === "month") {
    const month = calendar.months[calendar.months.indexOf(place.month) + step];
    return month === undefined ? null : withMonth(calendar, place, month);
  }
  const week = calendar.weeks[weekOf(calendar, place) + step];
  return week ? { ...place, week: week.monday, month: calendarWeekMonth(week) } : null;
}

/** The other view. The month of a week is that of the day the list shows, when it is one of the week. */
export function calendarPlaceTurn(calendar: SessionCalendar, place: CalendarPlace, listDay: Day | null): CalendarPlace {
  if (place.view === "month") return { ...withMonth(calendar, place, place.month), view: "week" };
  const week = calendar.weeks[weekOf(calendar, place)];
  if (!week) return { ...place, view: "month" };
  const inWeek = listDay !== null && week.days.some(({ date }) => date === listDay);
  return { ...place, view: "month", month: inWeek ? sessionCalendarMonthOf(listDay) : calendarWeekMonth(week) };
}

/** On that month; the week stays when it has a day of it, else it is the first one of the month. */
function withMonth(calendar: SessionCalendar, place: CalendarPlace, month: Day): CalendarPlace {
  const week = calendar.weeks[weekOf(calendar, place)];
  if (week && calendarWeekTouches(week, month)) return { ...place, month };
  const first = calendar.weeks.find((w) => calendarWeekTouches(w, month));
  return { ...place, month, week: first?.monday ?? place.week };
}
