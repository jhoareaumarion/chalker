import type { Day } from "../../src/rules/days";
import { frenchDay } from "../../src/rules/french";
import {
  type DateMark,
  type LoadBar,
  trendChartsGap,
  trendChartsLoad,
  trendChartsNights,
  trendChartsWhole,
} from "../../src/rules/trend-charts";
import type { LoadTrend, NightGaps } from "../../src/rules/trends";
import { compare } from "../comparison/compare";
import { coordinate, polyline, tick, under } from "./drawing";

type Input = { trend: LoadTrend; points: NightGaps[] | null } | { values: number[] } | { loads: number[] };

const date = (day: Day) => frenchDay(day, "d MMM");

const dates = (marks: readonly DateMark[]) => marks.map(({ x, day }) => under(x, date(day)));

const bars = (all: readonly LoadBar[], faint: boolean) =>
  all.flatMap(({ x, y, width, height, load, from, to }, i) => {
    const now = !faint && i === all.length - 1;
    const title = now
      ? `Trends.Chart.Now|${trendChartsWhole(load)}`
      : `Trends.Chart.Block|${date(from)}|${date(to)}|${trendChartsWhole(load)}`;
    const at = `x=${coordinate(x)} y=${coordinate(y)} width=${coordinate(width)} height=${coordinate(height)}`;
    return [`rect.tr-bar${faint ? ".tr-bar-faint" : ""}${now ? ".tr-bar-now" : ""} ${at}`, `title ${title}`];
  });

function drawLoad(trend: LoadTrend): string[] {
  const chart = trendChartsLoad(trend);
  const first = chart.bars[0] as LoadBar;
  const { mean } = chart;
  return [
    `svg.load-chart aria-label=Trends.Chart.Load|${date(first.from)}|${trendChartsWhole(chart.lowest)}|${trendChartsWhole(chart.highest)}`,
    ...chart.ticks.flatMap(({ value, y }) => tick(y, trendChartsWhole(value), 28, 34, 272)),
    ...bars(chart.bars, false),
    ...(mean
      ? [
          `line.tr-mean x1=${coordinate(mean.x1)} x2=${coordinate(mean.x2)} y1=${coordinate(mean.y)} y2=${coordinate(mean.y)}`,
        ]
      : []),
    ...dates(chart.dates),
  ];
}

function drawNights(points: NightGaps[], trend: LoadTrend): string[] | null {
  const chart = trendChartsNights(points, trend);
  const [first, today] = [points[0], points.at(-1)];
  if (!chart || !first || !today) return null;
  const gap = trendChartsGap(today.rmssd ?? 0);
  const rate = today.heartRate === null ? "" : `Trends.Nights.Aria.HeartRate|${trendChartsGap(today.heartRate)}`;
  return [
    `svg.load-chart aria-label=Trends.Nights.Aria|${date(first.day)}|${trendChartsGap(chart.lowest.gap)}|${date(chart.lowest.day)}|${gap}|${rate}`,
    ...bars(chart.bars, true),
    ...chart.ticks.flatMap(({ value, y }) =>
      tick(y, trendChartsGap(value), 28, 34, 272, value === 0 ? "lc-grid.tr-zero" : "lc-grid"),
    ),
    ...chart.rmssd.map((line) => polyline("lc-line", line)),
    ...chart.heartRate.map((line) => polyline("lc-line.lc-line-open", line)),
    `circle.lc-pt cx=${coordinate(chart.today.x)} cy=${coordinate(chart.today.y)} r=4`,
    `title Trends.Nights.Point|${gap}`,
    ...dates(chart.dates),
  ];
}

compare("trend-drawings", (input: Input) => {
  if ("values" in input) return input.values.map(trendChartsGap);
  if ("loads" in input) return input.loads.map(trendChartsWhole);
  const { trend, points } = input;
  return { load: drawLoad(trend), nights: points && drawNights(points, trend) };
});
