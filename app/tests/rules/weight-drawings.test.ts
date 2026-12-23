import { expect, it } from "vitest";
import type { Day } from "../../src/rules/days";
import { frenchDay } from "../../src/rules/french";
import { weightChartMonths, weightChartRender } from "../../src/rules/weight-chart";
import type { DayWeight } from "../../src/rules/weight-of-day";
import { compare } from "../comparison/compare";
import { coordinate, polyline, tick, under } from "./drawing";

/** The words of the chart are not a rule: `label` is the one of the C#. */
function draw(curve: DayWeight[], marked: DayWeight[]): string[] {
  const { ticks, months, lines, points } = weightChartRender(curve, marked);
  return [
    ...ticks.flatMap(({ value, y }) => tick(y, String(value), 20, 26, 272)),
    ...months.map(({ x, month, withYear }) => under(x, frenchDay(month, withYear ? "MMM yyyy" : "MMM"))),
    ...lines.map((line) => polyline("lc-line", line)),
    ...points.flatMap(({ x, y }) => [
      `circle.lc-pt-warmup cx=${coordinate(x)} cy=${coordinate(y)} r=3.5`,
      "title Point",
    ]),
  ];
}

compare("weight-drawings", (input: { curve: DayWeight[]; points: DayWeight[] } | { from: Day; to: Day }) =>
  "from" in input ? weightChartMonths(input.from, input.to) : draw(input.curve, input.points),
);

it("draws nothing without a day", () => {
  expect(weightChartRender([], [])).toEqual({ ticks: [], months: [], lines: [], points: [] });
});
