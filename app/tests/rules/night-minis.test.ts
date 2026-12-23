import type { LastNight } from "../../src/rules/night-bands";
import { nightMiniBand, nightMiniBars } from "../../src/rules/night-mini";
import { compare } from "../comparison/compare";
import { coordinate } from "./drawing";

/** This chart writes no decimal when it is 0. */
const short = (value: number) => coordinate(value).replace(/\.0$/, "");

function drawBand(value: number, low: number, high: number): string[] {
  const gauge = nightMiniBand(value, low, high);
  return [
    "svg.prep-mini aria-label=Band",
    "rect.prep-track x=2 y=6 width=196 height=12",
    `rect.prep-band x=${short(gauge.band.x)} y=6 width=${short(gauge.band.width)} height=12`,
    `circle.lc-pt cx=${short(gauge.value)} cy=12 r=8`,
  ];
}

function drawBars(night: LastNight): string[] {
  const { ticks, usual, bars } = nightMiniBars(night);
  return [
    "svg.prep-mini.prep-bars aria-label=Bars",
    ...ticks.flatMap(({ minutes, y }) => [
      `path.prep-grid d=M30 ${short(y)}H200`,
      `text.prep-axis x=27 y=${short(y + 3)} [${minutes}]`,
    ]),
    `rect.prep-usual-band x=30 y=${short(usual.y)} width=170 height=${short(usual.height)}`,
    ...bars.flatMap(({ x, y, width, height, wakeDate, times }) => [
      `rect.prep-bar${times ? ".prep-bar-last" : ""} x=${x} y=${short(y)} width=${width} height=${short(height)}`,
      `text.prep-axis.prep-day x=${x + 9} y=100 ${"DLMMJVS"[new Date(wakeDate).getUTCDay()]}`,
      ...(times ? [times.bed, times.wake] : []).map(
        (time) => `text.prep-axis.prep-bar-time x=${x + 9} y=${short(time.y)} [${time.minutes}]`,
      ),
    ]),
  ];
}

compare("night-minis", (input: { value: number; low: number; high: number } | { night: LastNight }) =>
  "night" in input ? drawBars(input.night) : drawBand(input.value, input.low, input.high),
);
