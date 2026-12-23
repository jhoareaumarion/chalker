import { Children, type ReactNode, useCallback, useEffect, useId, useState } from "react";
import { trainingTexts } from "../texts/texts";
import { IconButton } from "./IconButton";
import { reachOf, stopsOf, useSwipeRow } from "./useSwipeRow";

/** « À faire »: its title, then ToDoCard elements on one row. When they do not fit, two arrows and the place, « 1 / 4 ». */
export function ToDoRow({ title, children }: { title: string; children: ReactNode }) {
  const id = useId();
  const total = Children.count(children);
  const { row, move } = useSwipeRow();
  const [fits, setFits] = useState(true);
  const [at, setAt] = useState(0);
  const see = useCallback(() => {
    const list = row.current;
    if (!list) return;
    setFits(reachOf(list) <= 1);
    setAt(
      Math.max(
        0,
        stopsOf(list).findLastIndex((stop) => stop <= list.scrollLeft + 1),
      ),
    );
  }, [row]);
  useEffect(() => {
    if (!row.current) return;
    const observer = new ResizeObserver(see);
    observer.observe(row.current);
    return () => observer.disconnect();
  }, [row, see]);
  const step = (way: -1 | 1) => row.current && move(stopsOf(row.current), way);
  return (
    <section className="stack-sm" aria-labelledby={id}>
      <div className="title-row">
        <h2 id={id}>{title}</h2>
        {total > 1 && (
          <div className="title-actions todo-nav" hidden={fits}>
            <IconButton
              look="ghost"
              icon="i-back"
              name={trainingTexts("ToDo.Previous")}
              inactive={at === 0}
              onClick={() => step(-1)}
            />
            <span className="small muted num">{`${at + 1} / ${total}`}</span>
            <IconButton
              look="ghost"
              icon="i-chevron"
              name={trainingTexts("ToDo.Next")}
              inactive={at === total - 1}
              onClick={() => step(1)}
            />
          </div>
        )}
      </div>
      <ul className="family-tiles todo-row" ref={row} onScroll={see}>
        {children}
      </ul>
    </section>
  );
}
