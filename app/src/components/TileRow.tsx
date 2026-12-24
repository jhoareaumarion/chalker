import { type MouseEvent, type ReactNode, useCallback, useEffect, useRef, useState } from "react";
import { trainingTexts } from "../texts/texts";
import { SwipeArrow } from "./SwipeArrow";
import { stopsOf, useSwipeRow } from "./useSwipeRow";

/** The movements of a part, side by side: MovementTile. When they do not fit, the row is swiped, or moved by arrows. */
export function TileRow({ children }: { children: ReactNode }) {
  const nav = useRef<HTMLDivElement>(null);
  const [fits, setFits] = useState(true);
  const { row, before, after, move, sync } = useSwipeRow();
  const measure = useCallback(() => {
    const [first, last] = [row.current?.firstElementChild, row.current?.lastElementChild];
    if (!nav.current || !first || !last) return;
    // The room there is without the arrows. Nothing is written here: a list of years has thousands of rows, and each one
    // would have the whole page laid out again.
    const width = last.getBoundingClientRect().right - first.getBoundingClientRect().left;
    setFits(width - nav.current.clientWidth <= 1);
    sync();
  }, [row, sync]);
  useEffect(() => {
    if (!nav.current || !row.current) return;
    const resized = new ResizeObserver(measure);
    resized.observe(nav.current);
    const changed = new MutationObserver(measure);
    changed.observe(row.current, { childList: true });
    return () => {
      resized.disconnect();
      changed.disconnect();
    };
  }, [measure, row]);
  // On the card of a session, the row is above the link of the card so that it can be swiped: a tap still opens it.
  const open = (event: MouseEvent) => {
    if (event.target instanceof Element && event.target.closest("a, button, input, label")) return;
    nav.current?.closest(".card-link")?.querySelector<HTMLAnchorElement>("a.stretched")?.click();
  };
  const step = (way: -1 | 1) => {
    if (row.current) move(stopsOf(row.current), way);
  };
  return (
    <div className="tiles-nav" ref={nav}>
      <SwipeArrow way={-1} name={trainingTexts("Tiles.Previous")} hidden={fits} inactive={!before} onStep={step} />
      {/* biome-ignore lint/a11y/useKeyWithClickEvents: the link of the card has the keys. */}
      <ul className="tiles" ref={row} onScroll={sync} onClick={open}>
        {children}
      </ul>
      <SwipeArrow way={1} name={trainingTexts("Tiles.Next")} hidden={fits} inactive={!after} onStep={step} />
    </div>
  );
}
