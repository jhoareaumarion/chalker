import type { CompositionChart as Drawing } from "../../rules/composition-chart";
import { frenchDay } from "../../rules/french";

/** One mass of the scale over 90 days, in the style of the PR chart: CompositionChart.cs. */
export function CompositionChart({
  drawing: { ticks, months, line },
  description,
  latest,
}: {
  drawing: Drawing;
  /** The chart in words, for a screen reader. */
  description: string;
  /** What the dot of the last weigh-in says. */
  latest: string;
}) {
  const last = line.at(-1);
  return (
    <svg className="load-chart" viewBox="0 0 280 136" role="img" aria-label={description}>
      {ticks.map(({ value, y }) => (
        <g key={value}>
          <line className="lc-grid" x1={26} x2={272} y1={y} y2={y} />
          <text className="lc-tick" x={20} y={y + 4} textAnchor="end">
            {value}
          </text>
        </g>
      ))}
      {months.map(({ day, x }) => (
        <text key={day} className="lc-tick" x={x} y={133} textAnchor="middle">
          {frenchDay(day, "d MMM")}
        </text>
      ))}
      <polyline className="lc-line" points={line.map(({ x, y }) => `${x},${y}`).join(" ")} />
      {last && (
        <circle className="lc-pt" cx={last.x} cy={last.y} r={4.5}>
          <title>{latest}</title>
        </circle>
      )}
    </svg>
  );
}
