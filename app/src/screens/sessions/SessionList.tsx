import { Fragment, memo, useEffect, useEffectEvent, useMemo, useRef } from "react";
import { Button } from "../../components/Button";
import { CalendarKey } from "../../components/CalendarKey";
import { DayHeading } from "../../components/DayHeading";
import type { Day } from "../../rules/days";
import type { Movements } from "../../rules/movement";
import type { CalendarSession } from "../../rules/session-calendar";
import { SESSION_LIST_PAGE_SIZE, sessionListDay } from "../../rules/session-rows";
import { BookedCard } from "../bookings/BookedCard";
import { CardsAbove } from "./CardsAbove";
import { ListCalendar } from "./ListCalendar";
import { useAwaitedWorkout } from "./Proposal";
import { RowCard } from "./RowCard";
import type { ListCard } from "./readSessions";
import type { Proposals } from "./watchData";
import { sessionTexts } from "./words";

export interface SessionListProps {
  today: Day;
  /** Every session, for the calendar, the latest first. */
  all: readonly CalendarSession[];
  /** The place of the first one that is drawn. */
  from: number;
  /** Those that are drawn, whole. */
  cards: readonly ListCard[];
  movements: Movements;
  /** The workouts of the watch proposed to some of them. */
  proposals: Proposals;
  /** Asks for the sessions from a place to another. */
  onShow: (from: number, to: number) => void;
}

/** The sessions under their calendar, the latest first. */
export function SessionList({ today, all, from, cards, movements, proposals, onShow }: SessionListProps) {
  useAwaitedWorkout(proposals.awaited);
  const list = useRef<HTMLUListElement>(null);
  const above = useRef<HTMLDivElement>(null);
  const to = from + cards.length;
  const around = (at: number) => onShow(Math.max(at - SESSION_LIST_PAGE_SIZE, 0), at + SESSION_LIST_PAGE_SIZE);
  return (
    <>
      <ListCalendar today={today} sessions={all} list={list} above={above} from={from} to={to} onLoad={around} />
      {from > 0 && (
        <CardsAbove
          key={`${from}-${to}`}
          ref={above}
          sessions={all}
          from={from}
          // Those just above are added; further up, the others would be too many.
          onNear={(at) => (at < from - SESSION_LIST_PAGE_SIZE ? around(at) : onShow(from - SESSION_LIST_PAGE_SIZE, to))}
        />
      )}
      <Cards ref={list} today={today} cards={cards} movements={movements} proposals={proposals} />
      {to < all.length && <More key={to} onShow={() => onShow(from, to + SESSION_LIST_PAGE_SIZE)} />}
      <CalendarKey />
    </>
  );
}

interface CardsProps extends Pick<SessionListProps, "today" | "cards" | "movements" | "proposals"> {
  ref: React.Ref<HTMLUListElement>;
}

/** Not drawn again when the calendar moves. */
const Cards = memo(function Cards({ today, cards, movements, proposals, ref }: CardsProps) {
  const days = useMemo(() => new Map(cards.map(({ day, id }) => [day, id] as const).reverse()), [cards]);
  return (
    <ul className="stack-sm" ref={ref}>
      {cards.map(({ id, day, row, booking }) => {
        const heading = sessionListDay(day, today);
        return (
          <Fragment key={id}>
            {days.get(day) === id && (
              <DayHeading today={day === today}>
                {day === today ? sessionTexts("List.Today", heading) : heading}
              </DayHeading>
            )}
            {booking ? (
              <BookedCard booking={booking} />
            ) : (
              <RowCard row={row} movements={movements} proposal={proposals.proposed[id]} />
            )}
          </Fragment>
        );
      })}
    </ul>
  );
});

/** Shows the next ones as the end of the list comes near; it stays a button for the keyboard. */
function More({ onShow }: { onShow: () => void }) {
  const button = useRef<HTMLButtonElement>(null);
  const show = useEffectEvent(onShow);
  useEffect(() => {
    if (!button.current) return;
    const seen = new IntersectionObserver(([entry]) => entry?.isIntersecting && show(), {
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
