import type { BodyWeight } from "./body-weight";
import { addDays, type Day } from "./days";
import type { Decimal } from "./decimal";
import type { Point, Tick } from "./trend-charts";
import { monthsBetween, toDouble } from "./weight-chart";
import { weightsNewestFirst } from "./weights";

// CompositionChart.cs, and what Composition.cshtml.cs gives it: the body composition of the scale over the last 90 days.
// No level, no target, no advice.

/** The days of the chart, today included. */
export const COMPOSITION_CHART_DAYS = 90;

const LEFT = 26;
const RIGHT = 272;
const TOP = 12;
const BOTTOM = 116;

/** The kilos a chart covers at least, so that the noise of a scale does not look like a change. */
const MIN_SPAN = 3;

/** One mass at a weigh-in: the day and the time on the clock, "2026-12-04T00:42:10". */
export interface MassPoint {
  readonly at: string;
  readonly kg: Decimal;
}

/** The kilos every chart covers, so that a small change looks small, and those between two lines. */
export interface CompositionScale {
  readonly span: number;
  readonly step: number;
}

export function compositionChartScale(series: readonly (readonly MassPoint[])[]): CompositionScale {
  const widest = series
    .filter((points) => points.length > 0)
    .map((points) => {
      const kilos = points.map((p) => p.kg);
      const min = kilos.reduce((a, b) => (b.lessThan(a) ? b : a));
      const max = kilos.reduce((a, b) => (b.greaterThan(a) ? b : a));
      return ceiling(max) - min.floor().toInteger();
    });
  const span = Math.max(MIN_SPAN, ...widest);
  const step = span <= 6 ? 1 : span <= 12 ? 2 : span <= 30 ? 5 : 10;
  return { span: Math.ceil(span / step) * step, step };
}

const ceiling = (kg: Decimal) => {
  const floor = kg.floor();
  return floor.toInteger() + (floor.equals(kg) ? 0 : 1);
};

export interface CompositionChart {
  readonly ticks: readonly Tick[];
  /** The first day of each month. */
  readonly months: readonly { readonly day: Day; readonly x: number }[];
  readonly line: readonly Point[];
}

/** `points` are oldest first, two at least; the last one is marked. */
export function compositionChartRender(
  points: readonly MassPoint[],
  today: Day,
  { span, step }: CompositionScale,
): CompositionChart {
  const kilos = points.map((p) => toDouble(p.kg));
  const min = Math.min(...kilos);
  const max = Math.max(...kilos);
  // Centred on the values, on a whole line, and high enough for all of them.
  let low = Math.min(Math.floor(((min + max) / 2 - span / 2) / step) * step, Math.floor(min / step) * step);
  while (low + span < max) low += step;
  const end = Date.parse(`${addDays(today, 1)}T00:00:00Z`);
  const x = (at: string) =>
    RIGHT - ((end - Date.parse(`${at}Z`)) / 86_400_000 / COMPOSITION_CHART_DAYS) * (RIGHT - LEFT);
  const y = (kg: number) => BOTTOM - ((kg - low) / span) * (BOTTOM - TOP);
  return {
    ticks: Array.from({ length: span / step + 1 }, (_, i) => ({ value: low + i * step, y: y(low + i * step) })),
    months: monthsBetween(addDays(today, 1 - COMPOSITION_CHART_DAYS), today).map((day) => ({
      day,
      x: x(`${day}T00:00:00`),
    })),
    line: points.map((p) => ({ x: x(p.at), y: y(toDouble(p.kg)) })),
  };
}

/** What the page of the composition shows. */
export interface Composition {
  /** The latest weigh-in that has a composition, however old. */
  readonly last: BodyWeight;
  /** Those of the last 90 days, newest first. */
  readonly recent: readonly BodyWeight[];
  /** The masses with two values at least in those days, on the same scale. */
  readonly charts: readonly {
    readonly mass: "fat" | "muscle";
    readonly points: readonly MassPoint[];
    readonly chart: CompositionChart;
  }[];
}

/** Null when no weigh-in has a composition. */
export function compositionOf(weights: readonly BodyWeight[], today: Day): Composition | null {
  const latest = weightsNewestFirst(weights).filter((w) => w.fatMassKg !== null || w.muscleMassKg !== null);
  const last = latest[0];
  if (!last) return null;
  const since = addDays(today, 1 - COMPOSITION_CHART_DAYS);
  const recent = latest.filter((w) => w.measuredOn >= since);
  const series = (mass: (weight: BodyWeight) => Decimal | null) =>
    recent.toReversed().flatMap((w): MassPoint[] => {
      const kg = mass(w);
      return kg ? [{ at: `${w.measuredOn}T${w.measuredAt ?? "00:00:00"}`, kg }] : [];
    });
  const masses = [
    { mass: "fat", points: series((w) => w.fatMassKg) } as const,
    { mass: "muscle", points: series((w) => w.muscleMassKg) } as const,
  ].filter(({ points }) => points.length >= 2);
  const scale = compositionChartScale(masses.map(({ points }) => points));
  return {
    last,
    recent,
    charts: masses.map((m) => ({ ...m, chart: compositionChartRender(m.points, today, scale) })),
  };
}
