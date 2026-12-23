import {
  type CompositionScale,
  compositionChartRender,
  compositionChartScale,
  type MassPoint,
} from "../../src/rules/composition-chart";
import type { Day } from "../../src/rules/days";
import { frenchDay } from "../../src/rules/french";
import type { Point } from "../../src/rules/trend-charts";
import { compare } from "../comparison/compare";
import { coordinate, polyline, tick, under } from "./drawing";

function draw(points: MassPoint[], today: Day, scale: CompositionScale): string[] {
  const { ticks, months, line } = compositionChartRender(points, today, scale);
  const last = line.at(-1) as Point;
  return [
    "svg.load-chart aria-label=Mass",
    ...ticks.flatMap(({ value, y }) => tick(y, String(value), 20, 26, 272)),
    ...months.map(({ day, x }) => under(x, frenchDay(day, "d MMM"))),
    polyline("lc-line", line),
    `circle.lc-pt cx=${coordinate(last.x)} cy=${coordinate(last.y)} r=4.5`,
    "title Latest",
  ];
}

compare("composition-drawings", ({ series, today }: { series: MassPoint[][]; today: Day }) => {
  const scale = compositionChartScale(series);
  return { scale, charts: series.filter((points) => points.length > 0).map((points) => draw(points, today, scale)) };
});
