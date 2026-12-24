import { type RefObject, useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";
import { Calendar } from "../../components/Calendar";
import type { Day } from "../../rules/days";
import {
  type CalendarDay,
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
  sessionCalendarBuild,
  sessionCalendarMonthOf,
} from "../../rules/session-calendar";
import { sessionTexts } from "./words";

const TYPES = { wod: "Cal.Type.Wod", strength: "Cal.Type.Strength", renfo: "Cal.Type.Renfo" } as const;

/** The frames in which the cards around take their height. */
const SETTLING = 4;

export interface ListCalendarProps {
  today: Day;
  /** Every session, in the order of the list. */
  sessions: readonly CalendarSession[];
  /** The list under it: its cards are the first of the sessions, in the same order. */
  list: RefObject<HTMLElement | null>;
  loaded: number;
  /** Asks for that many cards at least. */
  onLoad: (count: number) => void;
}

/**
 * The calendar over the list, as sessions.js of the site moves it: it marks the day of the card in view, and a day that is
 * tapped scrolls the list to it.
 */
export function ListCalendar({ today, sessions, list, loaded, onLoad }: ListCalendarProps) {
  const calendar = useMemo(() => sessionCalendarBuild(sessions, today), [sessions, today]);
  const [place, setPlace] = useState<CalendarPlace>(() => calendarPlaceAt(calendar, "week", today));
  const [marked, setMarked] = useState<Day | null>(null);
  const element = useRef<HTMLElement>(null);
  /** The session of the card in view: the calendar follows only when another one comes. */
  const followed = useRef<string>(undefined);
  /** Where a tap on a day scrolled to: its mark holds until the athlete scrolls, as the last cards cannot reach the top. */
  const held = useRef<number>(undefined);
  /** The session of the day that was tapped, until its card is there. */
  const wanted = useRef<string>(undefined);
  const opened = useRef(false);

  const mark = (day: Day) => {
    setMarked(day);
    setPlace((now) => calendarPlaceAt(calendar, now.view, day));
  };

  const cards = () => list.current?.querySelectorAll<HTMLElement>(".session-fold") ?? [];

  /** The place of the first card that ends below the calendar. They follow one another: half of them go at each look. */
  const inView = () => {
    const all = cards();
    const top = Math.max(element.current?.getBoundingClientRect().bottom ?? 0, 0) + 16;
    let [from, to] = [0, all.length - 1];
    while (from < to) {
      const middle = Math.floor((from + to) / 2);
      if ((all[middle]?.getBoundingClientRect().bottom ?? 0) > top) to = middle;
      else from = middle + 1;
    }
    return sessions[from];
  };

  const follow = () => {
    if (held.current !== undefined && Math.abs(scrollY - held.current) < 2) return;
    held.current = undefined;
    const session = inView();
    if (!session || session.id === followed.current) return;
    followed.current = session.id;
    mark(session.performedOn);
  };

  const scrollToCard = (at: number) => {
    const card = cards()[at];
    if (!card) return;
    // The first card of a day is shown with the day that heads it.
    const before = card.previousElementSibling;
    const item = before?.classList.contains("day-sep") ? before : card;
    const height = element.current?.offsetHeight ?? 0;
    scrollTo({ top: item.getBoundingClientRect().top + scrollY - height - 8, behavior: "instant" });
  };

  /**
   * The cards that were never near the screen have a supposed height (app.css): those around get theirs once it is there,
   * and the list is put in place again.
   */
  const settle = (at: number) => {
    scrollToCard(at);
    held.current = scrollY;
    let frames = SETTLING;
    const again = () => {
      scrollToCard(at);
      held.current = scrollY;
      if (--frames > 0) requestAnimationFrame(again);
    };
    requestAnimationFrame(again);
  };

  const goTo = (id: string) => {
    const at = sessions.findIndex((session) => session.id === id);
    const session = sessions[at];
    if (!session) return;
    if (at >= loaded) {
      wanted.current = id;
      onLoad(at + 1);
      return;
    }
    wanted.current = undefined;
    settle(at);
    followed.current = inView()?.id;
    mark(session.performedOn);
    cards()[at]?.querySelector<HTMLElement>("a.stretched")?.focus({ preventScroll: true });
  };

  // biome-ignore lint/correctness/useExhaustiveDependencies: only when cards come.
  useLayoutEffect(() => {
    if (wanted.current !== undefined) goTo(wanted.current);
  }, [loaded]);

  // The list opens at today, below the plans of later days; back finds it where it was left.
  // biome-ignore lint/correctness/useExhaustiveDependencies: once.
  useEffect(() => {
    if (opened.current) return;
    opened.current = true;
    const first = sessions.findIndex(({ performedOn }) => performedOn <= today);
    if (first > 0) settle(first);
    const session = inView();
    if (!session) return;
    followed.current = session.id;
    mark(session.performedOn);
  }, []);

  useEffect(() => {
    let frame = 0;
    const scrolled = () => {
      frame ||= requestAnimationFrame(() => {
        frame = 0;
        follow();
      });
    };
    addEventListener("scroll", scrolled, { passive: true });
    return () => {
      removeEventListener("scroll", scrolled);
      cancelAnimationFrame(frame);
    };
  });

  // A card that takes the focus stops below the calendar, whatever its height (chalker.css).
  const { view, week: shownWeek, month: shownMonth } = place;
  const former = useRef(view);
  // The month is higher than the week, and than another month: it pushes the list, which must not be scrolled to stay in
  // place (app.css), or another card would come in view and turn the calendar back.
  // biome-ignore lint/correctness/useExhaustiveDependencies: a month has four to six weeks.
  useLayoutEffect(() => {
    if (view === "week" && former.current === view) return;
    former.current = view;
    const { style } = document.documentElement;
    style.overflowAnchor = "none";
    let frame = requestAnimationFrame(() => {
      frame = requestAnimationFrame(() => style.removeProperty("overflow-anchor"));
    });
    return () => {
      cancelAnimationFrame(frame);
      style.removeProperty("overflow-anchor");
    };
  }, [view, shownWeek, shownMonth]);

  // biome-ignore lint/correctness/useExhaustiveDependencies: a month has four to six weeks.
  useEffect(() => {
    const measure = () =>
      document.documentElement.style.setProperty("--cal-h", `${element.current?.offsetHeight ?? 0}px`);
    measure();
    addEventListener("resize", measure);
    return () => removeEventListener("resize", measure);
  }, [view, shownWeek, shownMonth]);

  const before = calendarPlaceStep(calendar, place, -1);
  const after = calendarPlaceStep(calendar, place, 1);
  const weeks = calendarPlaceWeeks(calendar, place);
  const [week] = weeks;

  const onFollow = (href: string) => {
    if (href === "#previous") return before && setPlace(before);
    if (href === "#next") return after && setPlace(after);
    if (href === "#other") return setPlace(calendarPlaceTurn(calendar, place, marked));
    goTo(href.slice(1));
  };

  const shown = ({ date, sessions: those }: CalendarDay) => {
    const type = calendarDayType({ date, sessions: those });
    return {
      date,
      number: Number(date.slice(8)),
      name: calendarDayName(date),
      sessions: those.map(({ planned }) => (planned ? ("planned" as const) : ("done" as const))),
      ...(type && { type: sessionTexts(TYPES[type]) }),
      ...(those[0] && { href: `#${those[0].id}` }),
      today: date === today,
      outside: place.view === "month" && sessionCalendarMonthOf(date) !== place.month,
      shown: date === marked,
    };
  };

  const period = () => {
    if (place.view === "month" || !week) return calendarMonthName(place.month);
    const { from, to } = calendarWeekEnds(week, today);
    return sessionTexts("Cal.Range", from, to);
  };

  return (
    <Calendar
      ref={element}
      view={place.view}
      period={period()}
      weeks={weeks.map(({ days }) => days.map(shown))}
      previous={before ? "#previous" : undefined}
      next={after ? "#next" : undefined}
      other="#other"
      onFollow={onFollow}
    />
  );
}
