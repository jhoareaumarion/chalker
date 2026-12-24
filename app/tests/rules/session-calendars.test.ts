import { describe, expect, it } from "vitest";
import { addDays } from "../../src/rules/days";
import {
  type CalendarPlace,
  type CalendarSession,
  calendarDayName,
  calendarDayType,
  calendarMonthName,
  calendarPlaceAt,
  calendarPlaceStep,
  calendarPlaceTurn,
  calendarPlaceWeeks,
  calendarWeekEnds,
  calendarWeekTouches,
  sessionCalendarBuild,
  sessionCalendarMonthAt,
  sessionCalendarWeekAt,
} from "../../src/rules/session-calendar";
import { compare } from "../comparison/compare";

const KEYS = { wod: "Cal.Type.Wod", strength: "Cal.Type.Strength", renfo: "Cal.Type.Renfo" } as const;

interface Input {
  sessions: CalendarSession[];
  today: string;
  shown: string;
}

compare("session-calendars", ({ sessions, today, shown }: Input) => {
  const calendar = sessionCalendarBuild(sessions, today);
  const { weeks, months } = calendar;
  const month = months[sessionCalendarMonthAt(calendar, shown)] ?? "";
  return {
    mondays: weeks.map((w) => w.monday),
    months,
    days: weeks
      .flatMap((w) => w.days)
      .filter((d) => d.sessions.length > 0)
      .map((d) => {
        const type = calendarDayType(d);
        return { date: d.date, sessions: d.sessions.map((s) => s.id), type: type && KEYS[type] };
      }),
    wholeWeeks: weeks.every((w) => w.days.length === 7 && w.days.every((d, i) => d.date === addDays(w.monday, i))),
    week: weeks[sessionCalendarWeekAt(calendar, shown)]?.monday,
    month,
    weeksOfMonth: weeks.filter((w) => calendarWeekTouches(w, month)).map((w) => w.monday),
  };
});

// _Calendar.cshtml and sessions.js, which the comparison cannot call.

const today = "2026-12-23";
const on = (performedOn: string): CalendarSession => ({
  id: performedOn,
  performedOn,
  planned: false,
  wod: true,
  strength: false,
  renfo: false,
});

describe("the texts of the calendar", () => {
  it.each([
    ["2026-12-07", "7", "13 déc."],
    ["2026-11-30", "30 nov.", "6 déc."],
    ["2026-12-28", "28 déc.", "3 janv. 2027"],
    ["2025-12-29", "29 déc.", "4 janv."],
  ])("names the week of %s", (monday, from, to) => {
    expect(calendarWeekEnds({ monday, days: [] }, today)).toStrictEqual({ from, to });
  });

  it("names a month and a day", () => {
    expect(calendarMonthName("2026-12-01")).toBe("Déc. 2026");
    expect(calendarDayName("2026-12-07")).toBe("lundi 7 décembre 2026");
  });
});

describe("the moves of the calendar", () => {
  // From October 2026 to January 2027.
  const calendar = sessionCalendarBuild([on("2027-01-04"), on("2026-10-15")], today);
  const at = (view: CalendarPlace["view"], day: string) => calendarPlaceAt(calendar, view, day);

  it("goes a week or a month at a time, up to the ends", () => {
    expect(calendarPlaceStep(calendar, at("week", today), 1)).toStrictEqual(at("week", "2026-12-31"));
    // The month of a week is that of its Thursday.
    expect(calendarPlaceStep(calendar, at("week", "2026-11-25"), 1)?.month).toBe("2026-12-01");
    expect(calendarPlaceStep(calendar, at("week", "2026-10-01"), -1)).toBeNull();
    expect(calendarPlaceStep(calendar, at("month", "2027-01-20"), 1)).toBeNull();
    expect(calendarPlaceStep(calendar, at("month", today), -1)).toStrictEqual({
      view: "month",
      month: "2026-11-01",
      week: "2026-10-26",
    });
    // The week stays when the other month has a day of it.
    expect(calendarPlaceStep(calendar, at("month", "2026-12-30"), 1)?.week).toBe("2026-12-28");
  });

  it("shows the weeks of the month, or one", () => {
    expect(calendarPlaceWeeks(calendar, at("week", today)).map((w) => w.monday)).toStrictEqual(["2026-12-21"]);
    expect(calendarPlaceWeeks(calendar, at("month", today)).map((w) => w.monday)).toStrictEqual([
      "2026-11-30",
      "2026-12-07",
      "2026-12-14",
      "2026-12-21",
      "2026-12-28",
    ]);
  });

  it("unfolds on the month of the day of the list, when the week has it", () => {
    const week = at("week", "2026-12-01");
    expect(calendarPlaceTurn(calendar, week, "2026-11-30").month).toBe("2026-11-01");
    expect(calendarPlaceTurn(calendar, week, "2026-12-06").month).toBe("2026-12-01");
    expect(calendarPlaceTurn(calendar, week, "2026-12-07").month).toBe("2026-12-01");
    expect(calendarPlaceTurn(calendar, week, "2026-11-29").month).toBe("2026-12-01");
    expect(calendarPlaceTurn(calendar, week, null).month).toBe("2026-12-01");
  });

  it("folds on the week it had, else on the first one of the month", () => {
    const month = calendarPlaceTurn(calendar, at("week", today), null);
    expect(calendarPlaceTurn(calendar, month, null)).toStrictEqual(at("week", today));
    const before = calendarPlaceStep(calendar, month, -1);
    expect(before && calendarPlaceTurn(calendar, before, null)).toMatchObject({ view: "week", week: "2026-10-26" });
  });
});
