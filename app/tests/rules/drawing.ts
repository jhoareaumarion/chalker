import { Decimal } from "../../src/rules/decimal";
import type { Point } from "../../src/rules/trend-charts";

// The lines that Drawing.cs makes of a chart of the site, for the tests that draw one from its points.

/** A coordinate as the site writes it: a point, one decimal, and the 15 first digits that C# keeps of a double. */
export function coordinate(value: number): string {
  // Below that, JavaScript writes a power of ten.
  const text = Decimal.of(Math.abs(value) < 1e-6 ? 0 : value.toPrecision(15))
    .round(1, "awayFromZero")
    .toString();
  return text.includes(".") ? text : `${text}.0`;
}

export const polyline = (kind: string, line: readonly Point[]): string =>
  `polyline.${kind} points=${line.map(({ x, y }) => `${coordinate(x)},${coordinate(y)}`).join(" ")}`;

/** A line across the chart and the value beside it. */
export const tick = (y: number, text: string, x: number, from: number, to: number, kind = "lc-grid"): string[] => [
  `line.${kind} x1=${from} x2=${to} y1=${coordinate(y)} y2=${coordinate(y)}`,
  `text.lc-tick x=${x} y=${coordinate(y + 4)} ${text}`,
];

/** What is written under the chart. */
export const under = (x: number, text: string): string => `text.lc-tick x=${coordinate(x)} y=133 ${text}`;
