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
}

/** The sessions of a week or of a month, one mark each. */
export function Calendar({ view, period, weeks, previous, next, other }: CalendarProps) {
  const unfolds = view === "week";
  return (
    <section className="cal" data-view={view} aria-label={trainingTexts("Calendar")}>
      <div className="cal-head">
        <Arrow name={trainingTexts("Calendar.Previous")} icon="i-back" href={previous} />
        <p className="cal-period">
          <span>
            <strong>{period}</strong>
          </span>
        </p>
        <Arrow name={trainingTexts("Calendar.Next")} icon="i-chevron" href={next} />
        <a
          className="btn btn-sm"
          href={other}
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
            <Day key={day.date} day={day} />
          ))}
        </div>
      ))}
    </section>
  );
}

function Arrow({ name, icon, href }: { name: string; icon: "i-back" | "i-chevron"; href: string | undefined }) {
  return (
    <a
      className="btn btn-sm"
      href={href}
      role={href ? undefined : "link"}
      aria-label={name}
      aria-disabled={href ? undefined : true}
    >
      <Icon name={icon} small />
    </a>
  );
}

function Day({ day }: { day: CalendarDay }) {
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
      aria-current={current}
      aria-label={[name, ...states, ...(type ? [type] : [])].join(", ")}
    >
      <span className="cal-num">{number}</span>
      <span className="cal-dots">
        {sessions.map((state, at) => (
          // biome-ignore lint/suspicious/noArrayIndexKey: a mark is its place.
          <i key={at} className={classes("cal-dot", state === "done" && "is-done")} />
        ))}
      </span>
      {type && <span className="cal-type">{type}</span>}
    </a>
  );
}
