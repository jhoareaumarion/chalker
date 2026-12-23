import { memo, type RefObject, useCallback, useEffect, useLayoutEffect, useRef } from "react";

export interface WheelColumnProps {
  /** « Durée : minutes ». */
  name: string;
  value: number;
  onChange: (value: number) => void;
  least: number;
  most: number;
  by?: number;
  /** After the values: « min ». */
  unit: string;
  /** A value in the column; as it is when nothing is given. */
  written?: (value: number) => string;
  /** A value for a screen reader: « 12 min ». */
  spoken: (value: number) => string;
}

const moves: Record<string, number> = { ArrowUp: 1, ArrowDown: -1, PageUp: 5, PageDown: -5 };

/** How long the column rests before the value under the band is chosen. */
const settling = 120;

/**
 * One column of a Wheel: the values scroll under a band. It is chosen by scrolling, by a tap or with the arrow keys.
 */
export function WheelColumn(props: WheelColumnProps) {
  const { name, value, onChange, least, most, by = 1, unit, written = String, spoken } = props;
  const column = useRef<HTMLDivElement>(null);
  const list = useRef<HTMLUListElement>(null);
  const last = Math.round((most - least) / by);
  const bound = (at: number) => Math.max(0, Math.min(last, at));
  const index = bound(Math.round((value - least) / by));
  // Rounded: 74.5 is not 40 + 345 × 0.1 to the last bit.
  const valueAt = (at: number) => Number((least + bound(at) * by).toFixed(4));

  const painted = useRef<Element>(null);
  /** Where show() put the column: the scroll it causes is not a choice (#932). */
  const drawn = useRef<number>(null);
  const settled = useRef<ReturnType<typeof setTimeout>>(undefined);
  const height = () =>
    list.current?.firstElementChild instanceof HTMLElement ? list.current.firstElementChild.offsetHeight : 0;
  const paint = useCallback((at: number) => {
    painted.current?.classList.remove("is-on");
    painted.current = list.current?.children[at] ?? null;
    painted.current?.classList.add("is-on");
  }, []);
  const show = useRef(() => {});
  show.current = () => {
    // The value has just been given: a choice still settling would put the old one back over it.
    clearTimeout(settled.current);
    paint(index);
    if (!column.current || height() === 0) return;
    column.current.scrollTop = index * height();
    drawn.current = column.current.scrollTop;
  };

  // biome-ignore lint/correctness/useExhaustiveDependencies: drawn again when the value or the values change.
  useLayoutEffect(() => show.current(), [index, least, last, by]);
  // Nothing is measured while the column is hidden.
  useEffect(() => {
    if (!column.current) return;
    const observer = new ResizeObserver(() => show.current());
    observer.observe(column.current);
    return () => {
      observer.disconnect();
      clearTimeout(settled.current);
    };
  }, []);

  const choose = useRef((_at: number) => {});
  choose.current = (at) => {
    // The bounds of the whole may refuse it: the column then goes back to its value.
    if (bound(at) !== index) onChange(valueAt(at));
    requestAnimationFrame(() => show.current());
  };

  return (
    <div className="wheel-unit">
      <div
        ref={column}
        className="wheel-col"
        role="spinbutton"
        tabIndex={0}
        aria-label={name}
        aria-valuemin={least}
        aria-valuemax={most}
        aria-valuenow={valueAt(index)}
        aria-valuetext={spoken(valueAt(index))}
        onScroll={() => {
          const box = column.current;
          if (!box || height() === 0 || box.scrollTop === drawn.current) return;
          const at = bound(Math.round(box.scrollTop / height()));
          paint(at);
          clearTimeout(settled.current);
          settled.current = setTimeout(() => {
            if (height() > 0) choose.current(at);
          }, settling);
        }}
        onKeyDown={(event) => {
          const move = moves[event.key];
          if (move) choose.current(index + move);
          else if (event.key === "Home") choose.current(0);
          else if (event.key === "End") choose.current(last);
          else return;
          event.preventDefault();
        }}
      >
        <Values list={list} least={least} by={by} count={last + 1} written={written} choose={choose} />
      </div>
      <span className="unit" aria-hidden="true">
        {unit}
      </span>
    </div>
  );
}

interface ValuesProps {
  list: RefObject<HTMLUListElement | null>;
  least: number;
  by: number;
  count: number;
  written: (value: number) => string;
  choose: RefObject<(at: number) => void>;
}

/** The values, drawn once: a weight has more than a thousand. */
const Values = memo(function Values({ list, least, by, count, written, choose }: ValuesProps) {
  return (
    <ul ref={list} role="presentation">
      {Array.from({ length: count }, (_, at) => {
        const value = Number((least + at * by).toFixed(4));
        return (
          <li key={value} aria-hidden="true" onClick={() => choose.current(at)}>
            {written(value)}
          </li>
        );
      })}
    </ul>
  );
});
