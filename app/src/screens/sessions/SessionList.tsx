import { Fragment, memo, useEffect, useMemo, useRef } from "react";
import { Button } from "../../components/Button";
import { CalendarKey } from "../../components/CalendarKey";
import { DayHeading } from "../../components/DayHeading";
import type { Day } from "../../rules/days";
import type { Movements } from "../../rules/movement";
import type { CalendarSession } from "../../rules/session-calendar";
import { SESSION_LIST_PAGE_SIZE, type SessionRow, sessionListDay, sessionListPages } from "../../rules/session-rows";
import { ListCalendar } from "./ListCalendar";
import { RowCard } from "./RowCard";
import { sessionTexts } from "./words";

export interface SessionListProps {
  today: Day;
  /** Every session, for the calendar, the latest first. */
  all: readonly CalendarSession[];
  /** The first of them, whole. */
  rows: readonly SessionRow[];
  movements: Movements;
  /** Asks for that many rows. */
  onShow: (count: number) => void;
}

/** The sessions under their calendar, the latest first. */
export function SessionList({ today, all, rows, movements, onShow }: SessionListProps) {
  const list = useRef<HTMLUListElement>(null);
  const next = rows.length + SESSION_LIST_PAGE_SIZE;
  return (
    <>
      <ListCalendar
        today={today}
        sessions={all}
        list={list}
        loaded={rows.length}
        onLoad={(count) => onShow(sessionListPages(count))}
      />
      <Cards ref={list} today={today} rows={rows} movements={movements} />
      {rows.length < all.length && <More key={next} onShow={() => onShow(next)} />}
      <CalendarKey />
    </>
  );
}

interface CardsProps extends Pick<SessionListProps, "today" | "rows" | "movements"> {
  ref: React.Ref<HTMLUListElement>;
}

/** Not drawn again when the calendar moves. */
const Cards = memo(function Cards({ today, rows, movements, ref }: CardsProps) {
  const days = useMemo(
    () => new Map(rows.map(({ session }) => [session.performedOn, session.id] as const).reverse()),
    [rows],
  );
  return (
    <ul className="stack-sm" ref={ref}>
      {rows.map((row) => {
        const { id, performedOn: day } = row.session;
        const heading = sessionListDay(day, today);
        return (
          <Fragment key={id}>
            {days.get(day) === id && (
              <DayHeading today={day === today}>
                {day === today ? sessionTexts("List.Today", heading) : heading}
              </DayHeading>
            )}
            <RowCard row={row} movements={movements} />
          </Fragment>
        );
      })}
    </ul>
  );
});

/** Shows the next ones as the end of the list comes near; it stays a button for the keyboard. */
function More({ onShow }: { onShow: () => void }) {
  const button = useRef<HTMLButtonElement>(null);
  const show = useRef(onShow);
  useEffect(() => {
    if (!button.current) return;
    const seen = new IntersectionObserver(([entry]) => entry?.isIntersecting && show.current(), {
      rootMargin: "0px 0px 400px 0px",
    });
    seen.observe(button.current);
    return () => seen.disconnect();
  }, []);
  return (
    <Button ref={button} block onClick={onShow}>
      {sessionTexts("List.More", String(SESSION_LIST_PAGE_SIZE))}
    </Button>
  );
}
