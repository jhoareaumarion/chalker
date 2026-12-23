import { type FormeBars, formeChartsLoad, formeChartsRmssd, formeChartsSleep } from "../../src/rules/forme-charts";
import type { NightBand } from "../../src/rules/night-bands";
import type { LoadTrend, NightsWeek } from "../../src/rules/trends";
import { compare } from "../comparison/compare";
import { coordinate } from "./drawing";

const draw = ({ bars, line }: FormeBars, kind: string) => [
  "svg.kpi-spark",
  ...bars.map(
    ({ x, y, width, height, isLast }) =>
      `rect.${kind}${isLast ? "-last" : ""} x=${coordinate(x)} y=${coordinate(y)} width=${coordinate(width)} height=${coordinate(height)}`,
  ),
  ...(line === null ? [] : [`path.kpi-mean d=M0 ${coordinate(line)}H100`]),
];

function drawRmssd(week: NightsWeek, usual: NightBand) {
  const { band, lines } = formeChartsRmssd(week, usual);
  return {
    band: `rect.kpi-band x=0 y=${coordinate(band.y)} width=100 height=${coordinate(band.height)}`,
    path: lines.map((line) => line.map(({ x, y }) => `${coordinate(x)} ${coordinate(y)}`).join(" L")),
  };
}

compare("forme-drawings", ({ trend, week, band }: { trend: LoadTrend; week: NightsWeek; band: NightBand }) => ({
  load: draw(formeChartsLoad(trend), "kpi-bar"),
  sleep: draw(formeChartsSleep(week), "kpi-sbar"),
  rmssd: drawRmssd(week, band),
}));
