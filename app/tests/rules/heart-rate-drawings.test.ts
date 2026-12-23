import { expect, it } from "vitest";
import { type HeartRateChart, heartRateChartRender } from "../../src/rules/heart-rate-chart";
import type { Workout } from "../../src/rules/workout";
import { compare, inputs } from "../comparison/compare";
import { coordinate, polyline, tick, under } from "./drawing";

/** "H:mm". */
const clock = (time: string) => time.slice(0, 5).replace(/^0/, "");

function draw({ bands, ticks, times, lines, peak }: HeartRateChart): string[] {
  const at = clock(peak.time);
  return [
    `svg.load-chart aria-label=Peak at ${at}`,
    ...bands.flatMap(({ zone, y, height }) => [
      `rect.hr-band.hr-band-${zone} x=26 y=${coordinate(y)} width=246 height=${coordinate(height)}`,
      `text.lc-tick x=276 y=${coordinate((y + y + height) / 2 + 4)} Z${zone}`,
    ]),
    ...ticks.flatMap(({ value, y }) => tick(y, String(value), 20, 26, 272)),
    ...times.map(({ x, time }) => under(x, clock(time))),
    ...lines.map((line) => polyline("lc-line", line)),
    `circle.lc-pt cx=${coordinate(peak.x)} cy=${coordinate(peak.y)} r=4.5`,
    `title Maximum at ${at}`,
  ];
}

compare("heart-rate-drawings", ({ workout, zone }: { workout: Workout; zone: string }) => {
  const chart = heartRateChartRender(workout, zone);
  return chart && draw(chart);
});

// WatchBlock.cs draws no chart then.
it("draws nothing without a heart rate", () => {
  const { workout } = inputs("heart-rate-drawings").get("A minute, a single value") as { workout: Workout };
  expect(heartRateChartRender({ ...workout, heartRate: null }, "UTC")).toBeNull();
  expect(heartRateChartRender({ ...workout, heartRate: [null] }, "UTC")).toBeNull();
});
