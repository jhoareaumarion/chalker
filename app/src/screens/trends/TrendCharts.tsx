import type { Day } from "../../rules/days";
import { frenchDay } from "../../rules/french";
import {
  type DateMark,
  type LoadBar,
  type Point,
  type Tick,
  trendChartsGap,
  trendChartsLoad,
  trendChartsNights,
  trendChartsWhole,
} from "../../rules/trend-charts";
import type { LoadTrend, NightGaps } from "../../rules/trends";
import { texts } from "./words";

// The two charts of « Tendances », drawn where the rules put their points.

export const trendsDate = (day: Day) => frenchDay(day, "d MMM");

/** The load of the blocks of 7 days: bars, the mean once there is one, a date under every other block. */
export function LoadBarsChart({ trend }: { trend: LoadTrend }) {
  const chart = trendChartsLoad(trend);
  const from = trend.blocks[0]?.start;
  if (!from) return null;
  const name = texts(
    "Trends.Chart.Load",
    trendsDate(from),
    trendChartsWhole(chart.lowest),
    trendChartsWhole(chart.highest),
  );
  return (
    <svg className="load-chart" viewBox="0 0 280 136" role="img" aria-label={name}>
      <Grid ticks={chart.ticks} text={trendChartsWhole} />
      <Bars bars={chart.bars} />
      {chart.mean && (
        <line className="tr-mean" x1={chart.mean.x1} x2={chart.mean.x2} y1={chart.mean.y} y2={chart.mean.y} />
      )}
      <Dates dates={chart.dates} />
    </svg>
  );
}

/** The gaps of the nights over the load in faint bars, today's RMSSD marked; nothing before the bands are active. */
export function NightGapsChart({ points, trend }: { points: readonly NightGaps[]; trend: LoadTrend }) {
  const chart = trendChartsNights(points, trend);
  const first = points[0];
  const today = points.at(-1);
  if (!chart || !first || today?.rmssd == null) return null;
  const gap = trendChartsGap(today.rmssd);
  const name = texts(
    "Trends.Nights.Aria",
    trendsDate(first.day),
    trendChartsGap(chart.lowest.gap),
    trendsDate(chart.lowest.day),
    gap,
    today.heartRate === null ? "" : texts("Trends.Nights.Aria.HeartRate", trendChartsGap(today.heartRate)),
  );
  return (
    <svg className="load-chart" viewBox="0 0 280 136" role="img" aria-label={name}>
      <Bars bars={chart.bars} faint />
      <Grid ticks={chart.ticks} text={trendChartsGap} marked={0} />
      {chart.rmssd.map((line) => (
        <Line key={line[0]?.x} line={line} className="lc-line" />
      ))}
      {chart.heartRate.map((line) => (
        <Line key={line[0]?.x} line={line} className="lc-line lc-line-open" />
      ))}
      <circle className="lc-pt" cx={chart.today.x} cy={chart.today.y} r={4}>
        <title>{texts("Trends.Nights.Point", gap)}</title>
      </circle>
      <Dates dates={chart.dates} />
    </svg>
  );
}

/** The lines across a chart and their values; the one of `marked` a little stronger. */
function Grid({ ticks, text, marked }: { ticks: readonly Tick[]; text: (value: number) => string; marked?: number }) {
  return ticks.map(({ value, y }) => (
    <g key={value}>
      <line className={value === marked ? "lc-grid tr-zero" : "lc-grid"} x1={34} x2={272} y1={y} y2={y} />
      <text className="lc-tick" x={28} y={y + 4} textAnchor="end">
        {text(value)}
      </text>
    </g>
  ));
}

function Bars({ bars, faint }: { bars: readonly LoadBar[]; faint?: boolean }) {
  return bars.map(({ x, y, width, height, load, from, to }, i) => {
    const now = !faint && i === bars.length - 1;
    const kind = `tr-bar${faint ? " tr-bar-faint" : ""}${now ? " tr-bar-now" : ""}`;
    return (
      <rect key={from} className={kind} x={x} y={y} width={width} height={height} rx={2}>
        <title>
          {now
            ? texts("Trends.Chart.Now", trendChartsWhole(load))
            : texts("Trends.Chart.Block", trendsDate(from), trendsDate(to), trendChartsWhole(load))}
        </title>
      </rect>
    );
  });
}

function Line({ line, className }: { line: readonly Point[]; className: string }) {
  return <polyline className={className} points={line.map(({ x, y }) => `${x},${y}`).join(" ")} />;
}

function Dates({ dates }: { dates: readonly DateMark[] }) {
  return dates.map(({ x, day }) => (
    <text key={day} className="lc-tick" x={x} y={133} textAnchor="middle">
      {trendsDate(day)}
    </text>
  ));
}
