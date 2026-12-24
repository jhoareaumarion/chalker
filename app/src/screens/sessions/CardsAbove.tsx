import { type CSSProperties, type RefObject, useEffect, useEffectEvent } from "react";
import type { CalendarSession } from "../../rules/session-calendar";

/** How near the cards that are not drawn may come before they are asked for: they are there before they are seen. */
const NEAR = 3000;

export interface CardsAboveProps {
  ref: RefObject<HTMLDivElement | null>;
  /** Every session, in the order of the list. */
  sessions: readonly CalendarSession[];
  /** How many of them come before the first card that is drawn. */
  from: number;
  /** The end of them comes near, or one of them is in view: `at` is the place of the one at the top of the screen. */
  onNear: (at: number) => void;
}

/** The height of the cards that are not drawn, so that the list is as long as it would be with them. */
export function CardsAbove({ ref, sessions, from, onNear }: CardsAboveProps) {
  const near = useEffectEvent((element: HTMLElement) => onNear(placeAbove(element, from, 0) ?? from));
  useEffect(() => {
    const element = ref.current;
    if (!element) return;
    const seen = new IntersectionObserver(([entry]) => entry?.isIntersecting && near(element), {
      rootMargin: `${NEAR}px 0px 0px 0px`,
    });
    seen.observe(element);
    return () => seen.disconnect();
  }, [ref]);
  const days = new Set(sessions.slice(0, from).map(({ performedOn }) => performedOn)).size;
  return <div ref={ref} className="cards-above" style={{ "--cards": from, "--days": days } as CSSProperties} />;
}

/** Which of the `count` cards that are not drawn would be at that height of the screen; null when none is. */
export function placeAbove(element: HTMLElement, count: number, height: number): number | null {
  const { top, bottom } = element.getBoundingClientRect();
  if (height >= bottom) return null;
  return Math.max(Math.floor(((height - top) / (bottom - top)) * count), 0);
}
