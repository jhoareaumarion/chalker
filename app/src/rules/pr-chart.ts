import { Decimal } from "./decimal";
import { type EffortZone, type OneRepMax, setEffortZone } from "./one-rep-maxes";
import type { PrAttempt, PrSet, PrSetKind } from "./pr-attempts";
import type { Point, Tick } from "./trend-charts";
import { toDouble } from "./weight-chart";

// PrChart.cs: where the loads of a PR attempt draw over time, in a view box of 320 by 200. A point is a set, the gap
// between two points the rest; the zones of effort for the reps attempted are the bands behind.

const LEFT = 34;
const TOP = 18;
const BOTTOM = 170;
const SPAN = 272;

/** The step in kg at which the zones are looked for. */
const SAMPLE = 0.25;

/** A set. A set of a first-PR search is an example: the athlete chooses them as they go. */
export interface SetPoint extends Point {
  readonly set: PrSet;
  readonly kind: PrSetKind;
  /** The minute it starts at. */
  readonly minute: number;
}

export interface PrChart {
  readonly zones: readonly { readonly zone: EffortZone; readonly y: number; readonly height: number }[];
  readonly ticks: readonly Tick[];
  readonly minutes: readonly { readonly minute: number; readonly x: number }[];
  /** The PR, the estimate or the starting base, a line across the chart; null without one. */
  readonly reference: { readonly loadKg: Decimal; readonly y: number; readonly labelY: number } | null;
  /** The line up to the target, then the dashed one after it; empty when it is not drawn. */
  readonly solid: readonly Point[];
  readonly open: readonly Point[];
  readonly points: readonly SetPoint[];
  /** Where the load to reach is written. */
  readonly target: (Point & { readonly loadKg: Decimal }) | null;
}

/** The minute each set starts at: a set takes half a minute and a little more for each rep, then its rest. */
export function prChartStarts(sets: readonly PrSet[]): readonly number[] {
  let at = 0;
  return sets.map(({ reps, restSeconds }) => {
    const start = at;
    at += 0.5 + 0.05 * (reps - 1) + restSeconds / 60;
    return start;
  });
}

/** `attempt` has a set at least. */
export function prChartRender(attempt: PrAttempt): PrChart {
  const { sets, basis, max, referenceKg, targetKg } = attempt;
  const starts = prChartStarts(sets);
  const last = Math.max(starts.at(-1) ?? 0, 1);
  const loads = [...sets.map((s) => s.loadKg), ...(referenceKg ? [referenceKg] : [])].map(toDouble);
  const low = Math.floor((Math.min(...loads) - 5) / 10) * 10;
  const high = Math.ceil((Math.max(...loads) + 10) / 10) * 10;
  const tick = high - low <= 90 ? 10 : high - low <= 200 ? 20 : 50;
  const x = (minute: number) => LEFT + (minute / last) * SPAN;
  const y = (kg: number) => BOTTOM - ((kg - low) / (high - low)) * (BOTTOM - TOP);
  const every = last <= 7 ? 1 : 5;

  const search = basis === "firstPr";
  const points = sets.map((set, i): SetPoint => {
    const minute = starts[i] ?? 0;
    const kind = search && set.kind === "attempt" ? "example" : set.kind;
    return { x: x(minute), y: y(toDouble(set.loadKg)), set, kind, minute };
  });
  const solid = search ? [] : points.filter((p) => p.kind !== "extra" && p.kind !== "example");
  const lastSolid = solid.at(-1);
  const open = points.slice(lastSolid ? points.indexOf(lastSolid) : 0);
  const goesOn = search || sets.at(-1)?.kind === "extra";
  const target = search ? undefined : points.find((p) => p.kind === "target");
  const lineY = y(toDouble(referenceKg ?? Decimal.of(0)));
  return {
    zones: max ? zones(attempt.reps, max, low, high, y) : [],
    ticks: steps(low, high, tick).map((value) => ({ value, y: y(value) })),
    minutes: steps(0, last, every).map((minute) => ({ minute, x: x(minute) })),
    reference: referenceKg && { loadKg: referenceKg, y: lineY, labelY: Math.max(lineY - 6, 12) },
    solid: solid.length > 1 ? solid.map(at) : [],
    open: goesOn && open.length > 1 ? open.map(at) : [],
    points,
    target: targetKg && target ? { loadKg: targetKg, x: target.x + 6, y: Math.max(target.y - 22, 12) } : null,
  };
}

const at = ({ x, y }: Point): Point => ({ x, y });

const steps = (from: number, to: number, by: number) =>
  Array.from({ length: Math.floor((to - from) / by) + 1 }, (_, i) => from + i * by);

/** The zones of sets of `reps` against the 1RM, from the lowest load drawn to the highest. */
function zones(reps: number, max: OneRepMax, low: number, high: number, y: (kg: number) => number) {
  const bands: { zone: EffortZone; from: number; to: number }[] = [];
  for (const kg of steps(low, high, SAMPLE)) {
    const zone = setEffortZone(reps, Decimal.of(Math.max(kg, SAMPLE).toString()), max.loadKg);
    const band = bands.at(-1);
    if (!zone || band?.zone === zone) continue;
    const from = Math.max(kg - SAMPLE / 2, low);
    if (band) band.to = from;
    bands.push({ zone, from, to: high });
  }
  return bands.filter((b) => b.to > b.from).map(({ zone, from, to }) => ({ zone, y: y(to), height: y(from) - y(to) }));
}

/** What the legend under the chart explains, in its order: kinds of points, then the line of the reference. */
export function prChartLegend({
  basis,
  targetKg,
  sets,
}: PrAttempt): readonly (PrSetKind | "record" | "estimate" | "start")[] {
  if (basis === "firstPr") return ["warmup", "example"];
  const extra = basis === "estimate" && sets.some((s) => s.kind === "extra");
  return [
    "warmup",
    "attempt",
    ...(targetKg ? (["target"] as const) : []),
    ...(extra ? (["extra"] as const) : []),
    basis,
  ];
}
