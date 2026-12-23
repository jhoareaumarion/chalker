import { localTime } from "./local-time";
import { type Point, runs, type Tick } from "./trend-charts";
import { WORKOUT_HEART_RATE_STEP_SECONDS, type Workout } from "./workout";

// HeartRateChart.cs: where the heart rate of a workout draws, in a view box of 290 by 136.

const LEFT = 26;
const RIGHT = 272;
const TOP = 12;
const BOTTOM = 112;

/** The points drawn at most. */
const MAX_POINTS = 240;

/** The minutes between two times under the chart: the shortest that keeps six at most. */
const TIME_STEPS = [1, 2, 5, 10, 15, 20, 30, 60, 120, 240] as const;

export interface HeartRateChart {
  /** The five zones behind the line, zone 1 first; empty without them. */
  readonly bands: readonly { readonly zone: number; readonly y: number; readonly height: number }[];
  readonly ticks: readonly Tick[];
  /** The times on the clock of the athlete, "18:05:00". */
  readonly times: readonly { readonly x: number; readonly time: string }[];
  readonly lines: readonly (readonly Point[])[];
  /** The highest step, to mark only when the maximum is shown (`watchBlockOf`). */
  readonly peak: Point & { readonly time: string };
}

/** Null without a single value. */
export function heartRateChartRender(workout: Workout, zone: string): HeartRateChart | null {
  const steps = workout.heartRate ?? [];
  const values = steps.filter((bpm) => bpm !== null);
  if (values.length === 0) return null;
  const lowers = workout.zoneLowerLimits ?? [];
  const uppers = workout.zoneUpperLimits ?? [];
  const low = Math.floor(Math.min(...values, ...lowers) / 10) * 10;
  const high = Math.max(Math.ceil(Math.max(...values, ...uppers) / 10) * 10, low + 40);
  const tick = high - low <= 80 ? 20 : 40;
  // The whole workout, or as far as the samples go when they go further.
  const seconds = Math.max(workout.durationSeconds, (steps.length - 1) * WORKOUT_HEART_RATE_STEP_SECONDS, 1);
  const x = (second: number) => LEFT + (second / seconds) * (RIGHT - LEFT);
  const y = (bpm: number) => BOTTOM - ((bpm - low) / (high - low)) * (BOTTOM - TOP);
  const clock = (second: number) => localTime(new Date(Date.parse(workout.startsAt) + second * 1000), zone).time;

  const ticks: Tick[] = [];
  for (let bpm = Math.ceil(low / tick) * tick; bpm <= high; bpm += tick) ticks.push({ value: bpm, y: y(bpm) });
  const every = (TIME_STEPS.find((minutes) => Math.trunc(seconds / (minutes * 60)) < 6) ?? 240) * 60;
  const highest = Math.max(...values);
  const at = steps.indexOf(highest) * WORKOUT_HEART_RATE_STEP_SECONDS;
  return {
    bands: lowers.map((lower, i) => {
      const top = y(uppers[i] ?? lower);
      return { zone: i + 1, y: top, height: y(lower) - top };
    }),
    ticks,
    times: Array.from({ length: Math.trunc(seconds / every) + 1 }, (_, i) => ({
      x: x(i * every),
      time: clock(i * every),
    })),
    lines: heartRateChartLines(steps).map((line) => line.map(({ second, bpm }) => ({ x: x(second), y: y(bpm) }))),
    peak: { x: x(at), y: y(highest), time: clock(at) },
  };
}

/**
 * The stretches of the line, each of two points at least: a point is the mean of a few steps, at the time of the first; a
 * group without a value breaks the line.
 */
export function heartRateChartLines(
  steps: readonly (number | null)[],
): readonly (readonly { readonly second: number; readonly bpm: number }[])[] {
  const group = Math.max(1, Math.trunc((steps.length + MAX_POINTS - 1) / MAX_POINTS));
  const points = Array.from({ length: Math.ceil(steps.length / group) }, (_, i) => {
    const measured = steps.slice(i * group, (i + 1) * group).filter((bpm) => bpm !== null);
    if (measured.length === 0) return null;
    const bpm = measured.reduce((sum, value) => sum + value, 0) / measured.length;
    return { second: i * group * WORKOUT_HEART_RATE_STEP_SECONDS, bpm };
  });
  return runs(points);
}
