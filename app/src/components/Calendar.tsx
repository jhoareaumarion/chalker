import type { MouseEvent, Ref } from "react";
import { trainingTexts } from "../texts/texts";
import { classes } from "./classes";
import { Icon } from "./Icon";

export interface CalendarDay {
  /** « 2026-12-07 ». */
  date: string;
  /** « 7 ». */
  number: number;
  /** For a screen reader: « lundi 7 décembre 2026 ». */
  name: string;
  /** Its sessions; none when nothing is given. */
  sessions?: readonly ("done" | "planned")[];
  /** Under its sessions, when they are of one type: « WOD », « FORCE », « RENFO ». */
  type?: string;
  /** Where a day with sessions leads. */
  href?: string;
  today?: boolean;
  /** Of the month before or after. */
  outside?: boolean;
  /** The list under the calendar is on this day. */
  shown?: boolean;
}

export interface CalendarProps {
  /** The week alone, or the whole month. */
  view: "week" | "month";
  /** « 7 – 13 déc. ». */
  period: string;
  /** Each from Monday to Sunday. */
  weeks: readonly (readonly CalendarDay[])[];
  /** Where the arrows lead; not given at the first period, and at the last one. */
  previous?: string | undefined;
  next?: string | undefined;
  /** Where the button at the end leads: from the week to the month, and back. */
  other: string;
  /** The calendar moves by itself: called with the address of what is tapped, in place of opening it. */
  onFollow?: ((href: string) => void) | undefined;
  ref?: Ref<HTMLElement>;
}

/** The marks of a day at most; a screen reader says every session. */
const MAX_MARKS = 4;

/** The sessions of a week or of a month, one mark each. */
export function Calendar({ view, period, weeks, previous, next, other, onFollow, ref }: CalendarProps) {
  const unfolds = view === "week";
  return (
    <section ref={ref} className="cal" data-view={view} aria-label={trainingTexts("Calendar")}>
      <div className="cal-head">
        <Arrow name={trainingTexts("Calendar.Previous")} icon="i-back" href={previous} onFollow={onFollow} />
        <p className="cal-period">
          <span>
            <strong>{period}</strong>
          </span>
        </p>
        <Arrow name={trainingTexts("Calendar.Next")} icon="i-chevron" href={next} onFollow={onFollow} />
        <a
          className="btn btn-sm"
          href={other}
          onClick={followed(onFollow, other)}
          aria-label={trainingTexts(unfolds ? "Calendar.Unfold" : "Calendar.Fold")}
        >
          {trainingTexts(unfolds ? "Calendar.Month" : "Calendar.Week")}{" "}
          <Icon name={unfolds ? "i-down" : "i-up"} small />
        </a>
      </div>
      <div className="cal-grid cal-dows" aria-hidden="true">
        {[...trainingTexts("Calendar.Days")].map((day, at) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: two days have the same letter.
          <span key={at}>{day}</span>
        ))}
      </div>
      {weeks.map((days) => (
        <div key={days[0]?.date} className="cal-grid">
          {days.map((day) => (
            <Day key={day.date} day={day} onFollow={onFollow} />
          ))}
        </div>
      ))}
    </section>
  );
}

type Follow = CalendarProps["onFollow"];

const followed = (onFollow: Follow, href: string | undefined) =>
  onFollow && href
    ? (event: MouseEvent) => {
        event.preventDefault();
        onFollow(href);
      }
    : undefined;

interface ArrowProps {
  name: string;
  icon: "i-back" | "i-chevron";
  href: string | undefined;
  onFollow: Follow;
}

function Arrow({ name, icon, href, onFollow }: ArrowProps) {
  return (
    <a
      className="btn btn-sm"
      href={href}
      onClick={followed(onFollow, href)}
      role={href ? undefined : "link"}
      // The one that was just tapped may have nowhere left to go: it keeps the focus.
      tabIndex={href ? undefined : 0}
      aria-label={name}
      aria-disabled={href ? undefined : true}
    >
      <Icon name={icon} small />
    </a>
  );
}

function Day({ day, onFollow }: { day: CalendarDay; onFollow: Follow }) {
  const { number, name, sessions = [], type, href, today, outside, shown } = day;
  const className = classes("cal-day", today && "is-today", outside && "is-out", shown && "is-shown");
  const current = today ? "date" : undefined;
  if (sessions.length === 0) {
    return (
      <span className={className} aria-current={current}>
        <span className="cal-num">{number}</span>
      </span>
    );
  }
  const states = sessions.map((state) => trainingTexts(state === "done" ? "Calendar.Done" : "Calendar.Planned"));
  return (
    <a
      className={className}
      href={href}
      onClick={followed(onFollow, href)}
      aria-current={current}
      aria-label={[name, ...states, ...(type ? [type] : [])].join(", ")}
    >
      <span className="cal-num">{number}</span>
      <span className="cal-dots">
        {sessions.slice(0, MAX_MARKS).map((state, at) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: a mark is its place.
          <i key={at} className={classes("cal-dot", state === "done" && "is-done")} />
        ))}
      </span>
      {type && <span className="cal-type">{type}</span>}
    </a>
  );
}
