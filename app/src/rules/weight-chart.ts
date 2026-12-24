import { type Day, dayNumber } from "./days";
import type { Decimal } from "./decimal";
import { type Point, runs, type Tick } from "./trend-charts";
import type { DayWeight } from "./weight-of-day";

// WeightChart.cs: where the weight draws under the records, in a view box of 280 by 136.

const LEFT = 26;
const RIGHT = 272;
const TOP = 12;
const BOTTOM = 116;

/** The first day of a month, written under a chart, with its year when `withYear`. */
export interface MonthMark {
  readonly month: Day;
  readonly withYear: boolean;
}

export interface WeightChart {
  readonly ticks: readonly Tick[];
  readonly months: readonly (MonthMark & { readonly x: number })[];
  /** Broken where days have no weight; a day alone has no line. */
  readonly lines: readonly (readonly Point[])[];
  /** The dots of the days given, in their order. */
  readonly points: readonly Point[];
}

/** `curve` is not empty and in the order of the days; `points` are the days of the records and their weights. */
export function weightChartRender(curve: readonly DayWeight[], points: readonly DayWeight[]): WeightChart {
  const from = curve[0]?.day;
  const to = curve.at(-1)?.day;
  if (from === undefined || to === undefined) return { ticks: [], months: [], lines: [], points: [] };
  const span = Math.max(dayNumber(to) - dayNumber(from), 1);
  const kilos = curve.map((c) => toDouble(c.kg));
  // Two kilos a line and four at least: the small swings of a week do not fill the height.
  const low = Math.floor(Math.min(...kilos) / 2) * 2;
  const high = Math.max(Math.ceil(Math.max(...kilos) / 2) * 2, low + 4);
  const x = (day: Day) => LEFT + ((dayNumber(day) - dayNumber(from)) / span) * (RIGHT - LEFT);
  const y = (kg: number) => BOTTOM - ((kg - low) / (high - low)) * (BOTTOM - TOP);
  const point = ({ day, kg }: DayWeight): Point => ({ x: x(day), y: y(toDouble(kg)) });
  const days = curve.flatMap((c, i) => {
    const previous = curve[i - 1];
    const broken = previous !== undefined && dayNumber(c.day) - dayNumber(previous.day) > 1;
    return broken ? [null, point(c)] : [point(c)];
  });
  return {
    ticks: Array.from({ length: (high - low) / 2 + 1 }, (_, i) => ({ value: low + 2 * i, y: y(low + 2 * i) })),
    months: weightChartMonths(from, to).map((mark) => ({ ...mark, x: x(mark.month) })),
    lines: runs(days),
    points: points.map(point),
  };
}

/** `(double)kg` of C#, for a chart only. */
export const toDouble = (kg: Decimal) => Number(kg.toString());

/** The first of the month `months` after the one of a day. */
export function firstOfMonth(day: Day, months: number): Day {
  const count = Number(day.slice(0, 4)) * 12 + Number(day.slice(5, 7)) - 1 + months;
  return `${String(Math.trunc(count / 12)).padStart(4, "0")}-${String((count % 12) + 1).padStart(2, "0")}-01`;
}

/** The first days of the months from a day to another. */
export function monthsBetween(from: Day, to: Day): readonly Day[] {
  const months: Day[] = [];
  for (let i = from.endsWith("-01") ? 0 : 1; firstOfMonth(from, i) <= to; i++) months.push(firstOfMonth(from, i));
  return months;
}

/** The months written: at most four, evenly stepped, with the year on January and on the first one. */
export function weightChartMonths(from: Day, to: Day): readonly MonthMark[] {
  const months = monthsBetween(from, to);
  const count = months.length;
  // Every 1, 2, 3, 6 or 12 months, on months that divide the year; past four years, every few Januaries.
  const step = [1, 2, 3, 6, 12].find((s) => count <= s * 4) ?? 12 * Math.ceil(count / 48);
  return months
    .filter((month) => {
      const number = Number(month.slice(5, 7));
      return step <= 12 ? (number - 1) % step === 0 : number === 1 && Number(month.slice(0, 4)) % (step / 12) === 0;
    })
    .map((month, i) => ({ month, withYear: i === 0 || month.slice(5, 7) === "01" }));
}

/** What the chart of a curve that is not empty says in words: its span, and the weights it goes through. */
export function weightChartSummary(curve: readonly DayWeight[]) {
  const [first, ...others] = curve;
  if (!first) return null;
  const last = others.at(-1) ?? first;
  const kilos = curve.map((c) => c.kg).sort((a, b) => a.compare(b));
  return {
    from: first.day,
    to: last.day,
    lowest: kilos[0] ?? first.kg,
    highest: kilos.at(-1) ?? first.kg,
    first: first.kg,
    last: last.kg,
  };
}
