import { addDays, type Day } from "./days";
import { Decimal } from "./decimal";
import { frenchNumber } from "./french";
import { roundAwayFromZero } from "./round";
import { type LoadTrend, type NightGaps, TRENDS_BLOCKS, TRENDS_MEAN_BLOCKS } from "./trends";

// TrendCharts.cs: where the charts of the trends draw their points, in a view box of 280 by 136. The screen draws them,
// writes the dates and says the chart in words.

const LEFT = 34;
const RIGHT = 272;
const TOP = 10;
const BOTTOM = 116;
const SLOT = (RIGHT - LEFT) / TRENDS_BLOCKS;
const BAR_WIDTH = 18.4;

export interface Point {
  readonly x: number;
  readonly y: number;
}

/** A line across the chart and the value written beside it. */
export interface Tick {
  readonly value: number;
  readonly y: number;
}

export interface Bar extends Point {
  readonly width: number;
  readonly height: number;
}

/** The bar of 7 days. */
export interface LoadBar extends Bar {
  readonly load: number;
  readonly from: Day;
  readonly to: Day;
}

/** The first day of a block, written under it. */
export interface DateMark {
  readonly x: number;
  readonly day: Day;
}

export interface LoadChart {
  readonly ticks: readonly Tick[];
  /** Oldest first: the last is the last 7 days. */
  readonly bars: readonly LoadBar[];
  /** The mean of the 4 blocks before the last, over them: a reference, never a limit. */
  readonly mean: { readonly x1: number; readonly x2: number; readonly y: number } | null;
  readonly dates: readonly DateMark[];
  readonly lowest: number;
  readonly highest: number;
}

export function trendChartsLoad(trend: LoadTrend): LoadChart {
  const { max, step } = loadTop(trend);
  const loads = trend.blocks.map((block) => block.load);
  return {
    ticks: Array.from({ length: max / step + 1 }, (_, i) => ({ value: i * step, y: loadY(i * step, max) })),
    bars: loadBars(trend, max),
    mean:
      trend.mean === null
        ? null
        : {
            x1: LEFT + SLOT * (TRENDS_BLOCKS - 1 - TRENDS_MEAN_BLOCKS) + 2,
            x2: LEFT + SLOT * (TRENDS_BLOCKS - 1) - 2,
            y: loadY(trend.mean, max),
          },
    dates: loadDates(trend),
    lowest: Math.min(...loads),
    highest: Math.max(...loads),
  };
}

export interface NightsChart {
  /** The gaps, as fractions, around 0. */
  readonly ticks: readonly Tick[];
  /** The load behind, faint. */
  readonly bars: readonly LoadBar[];
  /** The runs of days with a value, each of two points at least. */
  readonly rmssd: readonly (readonly Point[])[];
  readonly heartRate: readonly (readonly Point[])[];
  readonly today: Point;
  readonly dates: readonly DateMark[];
  readonly lowest: { readonly day: Day; readonly gap: number };
}

/** The gaps of the nights over the load; null while the bands are not active today. */
export function trendChartsNights(points: readonly NightGaps[], trend: LoadTrend): NightsChart | null {
  const todayGap = points.at(-1)?.rmssd ?? null;
  if (todayGap === null) return null;
  // As much above 0 as below, 20 % at least, in whole ticks.
  const gaps = points.flatMap((p) => [p.rmssd, p.heartRate]).filter((gap) => gap !== null);
  const widest = Math.max(...gaps.map(Math.abs)) * 100;
  const tick = widest <= 20 ? 10 : 20;
  const bound = Math.max(20, Math.ceil(widest / tick) * tick);
  const y = (gap: number) => (TOP + BOTTOM) / 2 - ((gap * 100) / bound) * ((BOTTOM - TOP) / 2);
  const dayWidth = (RIGHT - LEFT) / points.length;
  const x = (index: number) => LEFT + (index + 0.5) * dayWidth;
  const lines = (values: readonly (number | null)[]) =>
    runs(values.map((gap, i) => (gap === null ? null : { x: x(i), y: y(gap) })));
  const known = points.flatMap(({ day, rmssd: gap }) => (gap === null ? [] : [{ day, gap }]));
  return {
    ticks: Array.from({ length: (2 * bound) / tick + 1 }, (_, i) => {
      const value = (i * tick - bound) / 100;
      return { value, y: y(value) };
    }),
    bars: loadBars(trend, loadTop(trend).max),
    rmssd: lines(points.map((p) => p.rmssd)),
    heartRate: lines(points.map((p) => p.heartRate)),
    today: { x: x(points.length - 1), y: y(todayGap) },
    dates: loadDates(trend),
    lowest: known.reduce((low, point) => (point.gap < low.gap ? point : low)),
  };
}

/** The runs of points that follow one another, those of a single point left out. */
export function runs<T>(points: readonly (T | null)[]): readonly (readonly T[])[] {
  const all: T[][] = [[]];
  for (const point of points) {
    if (point === null) all.push([]);
    else all.at(-1)?.push(point);
  }
  return all.filter((run) => run.length > 1);
}

/** A gap as the pages write it: "+18 %", "−4 %", "0 %", with the minus sign and a narrow no-break space. */
export const trendChartsGap = (gap: number): string => gapText(roundAwayFromZero(gap * 100));

/** A whole number of percents, as the pages write it. */
export function gapText(percent: number): string {
  const sign = percent < 0 ? "\u2212" : percent > 0 ? "+" : "";
  return `${sign}${Math.abs(percent)}\u202f%`;
}

/** A whole number with its thousands apart: "1 240". */
export const trendChartsWhole = (value: number): string => frenchNumber(Decimal.of(roundAwayFromZero(value)), "N0");

/** The top of the scale of the loads, in 4 ticks at most of 1, 2, 2.5 or 5 times a power of ten. */
function loadTop(trend: LoadTrend): { readonly max: number; readonly step: number } {
  const highest = Math.max(...trend.blocks.map((block) => block.load), trend.mean ?? 0);
  for (let power = 1; ; power *= 10) {
    for (const step of [power, 2 * power, Math.trunc((5 * power) / 2), 5 * power]) {
      const ticks = Math.ceil(highest / step);
      if (ticks <= 4) return { max: Math.max(ticks, 1) * step, step };
    }
  }
}

const loadY = (load: number, max: number) => BOTTOM - (load / max) * (BOTTOM - TOP);

const loadBars = (trend: LoadTrend, max: number): readonly LoadBar[] =>
  trend.blocks.map(({ start, load }, i) => {
    const y = loadY(load, max);
    return {
      x: LEFT + i * SLOT + (SLOT - BAR_WIDTH) / 2,
      y,
      width: BAR_WIDTH,
      height: BOTTOM - y,
      load,
      from: start,
      to: addDays(start, 6),
    };
  });

/** Under every other block, from the first. */
const loadDates = (trend: LoadTrend): readonly DateMark[] =>
  trend.blocks.map(({ start }, i) => ({ x: LEFT + (i + 0.5) * SLOT, day: start })).filter((_, i) => i % 2 === 0);
