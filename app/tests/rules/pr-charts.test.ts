import type { Decimal } from "../../src/rules/decimal";
import { frenchNumber } from "../../src/rules/french";
import type { PrAttempt } from "../../src/rules/pr-attempts";
import { prChartLegend, prChartRender, type SetPoint } from "../../src/rules/pr-chart";
import { prPlanTiles, type SetTile } from "../../src/rules/pr-plan";
import type { EffortOf } from "../../src/rules/set-effort-view";
import { compare } from "../comparison/compare";
import { coordinate, polyline, tick } from "./drawing";

const kg = (load: Decimal) => frenchNumber(load, "0.##");

const capital = (word: string) => word.charAt(0).toUpperCase() + word.slice(1);

const ZONES = { inReserve: "reserve", nearMax: "near", beyondMax: "beyond" };

const LINES: Partial<Record<PrAttempt["basis"], string>> = { record: "Pr", start: "Start" };

const dot = ({ x, y, set, kind, minute }: SetPoint) => {
  const css =
    { warmup: ".lc-pt-warmup", attempt: "", target: ".lc-target" }[kind as string] ?? ".lc-pt-warmup.lc-pt-open";
  const from = coordinate(minute).replace(".0", "").replace(".", ",");
  return [
    `circle.lc-pt${css} cx=${coordinate(x)} cy=${coordinate(y)} r=${kind === "target" ? 6 : 4.5}`,
    `title Chart.Point|${set.reps}|${kg(set.loadKg)}|Chart.Kind.${capital(kind)}|${from}`,
  ];
};

function draw(attempt: PrAttempt): string[] {
  const { zones, ticks, minutes, reference, solid, open, points, target } = prChartRender(attempt);
  return [
    ...zones.map(
      ({ zone, y, height }) =>
        `rect.lc-zone.lc-effort-${ZONES[zone]} x=34 y=${coordinate(y)} width=276 height=${coordinate(height)}`,
    ),
    ...ticks.flatMap(({ value, y }) => tick(y, String(value), 28, 34, 310)),
    ...minutes.map(({ minute, x }) => `text.lc-tick x=${coordinate(x)} y=186 ${minute}`),
    "text.lc-tick x=310 y=198 Chart.Minutes",
    "text.lc-tick x=28 y=10 Chart.Kg",
    ...(reference
      ? [
          `line.lc-pr x1=34 x2=310 y1=${coordinate(reference.y)} y2=${coordinate(reference.y)}`,
          `text.lc-label x=38 y=${coordinate(reference.labelY)} Chart.${LINES[attempt.basis] ?? "Estimate"}|${kg(reference.loadKg)}`,
        ]
      : []),
    ...(solid.length > 0 ? [polyline("lc-line", solid)] : []),
    ...(open.length > 0 ? [polyline("lc-line.lc-line-open", open)] : []),
    ...points.flatMap(dot),
    ...(target
      ? [
          `text.lc-label.lc-label-target x=${coordinate(target.x)} y=${coordinate(target.y)} Chart.Target|${kg(target.loadKg)}`,
        ]
      : []),
  ];
}

const LEGEND: Record<string, string> = { attempt: "Work", record: "Pr" };

const VIEWS = {
  inReserve: { zoneClass: "effort-reserve", icon: "i-check" },
  nearMax: { zoneClass: "effort-near", icon: "i-warn" },
  beyondMax: { zoneClass: "effort-beyond", icon: "i-up" },
};

function restText(seconds: number) {
  const [minutes, left] = [Math.trunc(seconds / 60), seconds % 60];
  if (left === 0) return `Plan.Rest.Min|${minutes}`;
  return minutes === 0 ? `Plan.Rest.Sec|${left}` : `Plan.Rest.MinSec|${minutes}|${left}`;
}

function tile(of: SetTile) {
  if (of.kind === "rest") {
    const scheme = restText(of.restSeconds);
    return { rest: true, name: "Plan.Rest", scheme, effort: null, tag: null, target: false };
  }
  const { kind, reps, loadKg, effort } = of;
  return {
    rest: false,
    name: "Lift",
    scheme: `${reps} × ${kg(loadKg)} kg`,
    effort: effort && { ...effort, ...VIEWS[effort.zone] },
    tag: kind === "attempt" ? null : `Plan.Tag.${capital(kind)}`,
    target: kind === "target",
  };
}

compare("pr-charts", ({ attempt, maxKg, basis }: { attempt: PrAttempt; maxKg: Decimal | null; basis: EffortOf }) => ({
  chart: draw(attempt),
  legend: prChartLegend(attempt).map((key) => `Chart.Legend.${LEGEND[key] ?? capital(key)}`),
  tiles: prPlanTiles(attempt, maxKg, basis).map(tile),
}));
