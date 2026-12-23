import { useCallback, useEffect, useRef, useState } from "react";

/** How far a row can be swiped. */
export const reachOf = (row: HTMLElement) => row.scrollWidth - row.clientWidth;

/** Where each item of a row snaps; the last ones cannot reach the left edge. */
export function stopsOf(row: HTMLElement): number[] {
  const items = [...row.children].filter((item) => item instanceof HTMLElement);
  return items.map((item) => Math.min(item.offsetLeft - (items[0]?.offsetLeft ?? 0), reachOf(row)));
}

/** A row that is swiped, and its arrows: what is left on each side, and one stop further per press. */
export function useSwipeRow() {
  const row = useRef<HTMLUListElement>(null);
  const [sides, setSides] = useState({ before: false, after: false });
  // Where the last press is heading, so that a press during the glide goes one stop further.
  const aim = useRef<number>(null);
  const sync = useCallback(() => {
    const list = row.current;
    if (!list) return;
    if (aim.current !== null && Math.abs(list.scrollLeft - aim.current) < 1) aim.current = null;
    const before = list.scrollLeft > 1;
    const after = list.scrollLeft < reachOf(list) - 1;
    setSides((old) => (old.before === before && old.after === after ? old : { before, after }));
  }, []);
  const move = useCallback((stops: readonly number[], way: -1 | 1) => {
    const list = row.current;
    if (!list) return;
    const from = aim.current ?? list.scrollLeft;
    const left = way > 0 ? stops.find((stop) => stop > from + 1) : stops.findLast((stop) => stop < from - 1);
    if (left === undefined) return;
    aim.current = left;
    const still = matchMedia("(prefers-reduced-motion: reduce)").matches;
    list.scrollTo({ left, behavior: still ? "auto" : "smooth" });
  }, []);
  useEffect(() => {
    const list = row.current;
    if (!list) return;
    const observer = new ResizeObserver(sync);
    observer.observe(list);
    // A swipe, the wheel or the focus moving to an item takes over from the arrows.
    const release = () => {
      aim.current = null;
    };
    const takeovers = ["pointerdown", "wheel", "focusin"];
    for (const takeover of takeovers) list.addEventListener(takeover, release, { passive: true });
    return () => {
      observer.disconnect();
      for (const takeover of takeovers) list.removeEventListener(takeover, release);
    };
  }, [sync]);
  return { row, ...sides, move, sync };
}
