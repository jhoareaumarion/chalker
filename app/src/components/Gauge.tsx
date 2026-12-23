import { classes } from "./classes";

export type GaugeCell = "done" | "started" | "empty";

/** A few cells, filled or not. A drawing only: the count is written beside it. */
export function Gauge({ cells, look }: { cells: readonly GaugeCell[]; look?: "weeks" | "skill" }) {
  return (
    <span
      className={classes("gauge", look === "weeks" && "kpi-weeks", look === "skill" && "prog-gauge")}
      aria-hidden="true"
    >
      {cells.map((cell, at) => (
        // biome-ignore lint/suspicious/noArrayIndexKey: a cell is its place.
        <i key={at} className={cell === "empty" ? undefined : `is-${cell}`} />
      ))}
    </span>
  );
}
