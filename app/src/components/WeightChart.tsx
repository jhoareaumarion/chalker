import type { Day } from "../rules/days";
import { frenchDay } from "../rules/french";
import { weightChartRender } from "../rules/weight-chart";
import type { DayWeight } from "../rules/weight-of-day";

export interface WeightChartProps {
  /** The weight day by day, not empty. */
  curve: readonly DayWeight[];
  /** The days with a dot, and what each says: « 140 kg, le 12 avr. 2026 ». */
  points: readonly (DayWeight & { readonly title: string })[];
  /** The chart in words, for a screen reader. */
  description: string;
}

/** The weight of the athlete over time: one neutral line, broken where days have no weight, a dot for each point. */
export function WeightChart({ curve, points, description }: WeightChartProps) {
  const chart = weightChartRender(curve, points);
  const month = (day: Day, withYear: boolean) => frenchDay(day, withYear ? "MMM yyyy" : "MMM");
  return (
    <svg className="load-chart" viewBox="0 0 280 136" role="img" aria-label={description}>
      {chart.ticks.map(({ value, y }) => (
        <g key={value}>
          <line className="lc-grid" x1={26} x2={272} y1={y} y2={y} />
          <text className="lc-tick" x={20} y={y + 4} textAnchor="end">
            {value}
          </text>
        </g>
      ))}
      {chart.months.map(({ x, month: first, withYear }) => (
        <text key={first} className="lc-tick" x={x} y={133} textAnchor="middle">
          {month(first, withYear)}
        </text>
      ))}
      {chart.lines.map((line) => (
        <polyline key={line[0]?.x} className="lc-line" points={line.map(({ x, y }) => `${x},${y}`).join(" ")} />
      ))}
      {chart.points.map(({ x, y }, i) => (
        // biome-ignore lint/suspicious/noArrayIndexKey: two records of a day have the same dot.
        <circle key={i} className="lc-pt-warmup" cx={x} cy={y} r={3.5}>
          <title>{points[i]?.title}</title>
        </circle>
      ))}
    </svg>
  );
}
