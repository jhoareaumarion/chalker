import type { NightBand } from "./night-bands";
import { type Bar, type Point, runs } from "./trend-charts";
import type { LoadTrend, NightsWeek } from "./trends";

// FormeCharts.cs: where the small charts of the tiles draw, in a view box of 100 by 24. They are decoration: the figure
// is in the text of the tile.

const HEIGHT = 24;
const TOP = 2;

/** Bars from zero, and the height of a dashed line over them, a reference and never a limit. */
export interface FormeBars {
  readonly bars: readonly FormeBar[];
  readonly line: number | null;
}

export interface FormeBar extends Bar {
  /** The last 7 days, or the last night. */
  readonly isLast: boolean;
}

/** The 8 blocks of 7 days, and the mean of the 4 before the last. */
export const formeChartsLoad = (trend: LoadTrend): FormeBars =>
  bars(
    trend.blocks.map((block) => block.load),
    trend.mean,
    12.5,
    9.5,
  );

/** The last 7 nights, and the usual duration. */
export const formeChartsSleep = (week: NightsWeek): FormeBars => bars(week.seconds, week.usualSeconds, 14.3, 11.3);

/** A value of 0 or none leaves its place empty; nothing is drawn when all do and there is no line. */
function bars(values: readonly (number | null)[], line: number | null, slot: number, width: number): FormeBars {
  const max = Math.max(...values.map((value) => value ?? 0), line ?? 0);
  if (max <= 0) return { bars: [], line: null };
  const yOf = (value: number) => HEIGHT - (value / max) * (HEIGHT - TOP);
  return {
    bars: values.flatMap((value, i) => {
      if (value === null || value <= 0) return [];
      const y = yOf(value);
      return [{ x: 1.5 + slot * i, y, width, height: HEIGHT - y, isLast: i === values.length - 1 }];
    }),
    line: line === null ? null : yOf(line),
  };
}

/** The usual values as a band, and the last 7 nights as lines over it, broken where a night has no value. */
export function formeChartsRmssd(week: NightsWeek, band: NightBand) {
  const values = [...week.rmssd.filter((value) => value !== null), band.low, band.high];
  const low = Math.min(...values);
  const span = Math.max(Math.max(...values) - low, 1e-6);
  const y = (value: number) => 22 - ((value - low) / span) * 20;
  const points = week.rmssd.map((value, i): Point | null => (value === null ? null : { x: 2 + 16 * i, y: y(value) }));
  return { band: { y: y(band.high), height: y(band.low) - y(band.high) }, lines: runs(points) };
}
