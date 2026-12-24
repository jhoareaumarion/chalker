import { heartRateChartRender } from "../../src/rules/heart-rate-chart";
import { watchBlockOf, zoneStackOf } from "../../src/rules/watch-block";
import {
  type WatchText,
  watchChartName,
  watchChartPeak,
  watchHeartRate,
  watchLine,
  watchSource,
  zoneStackLabel,
} from "../../src/rules/watch-texts";
import type { Workout } from "../../src/rules/workout";
import { workoutViewOf } from "../../src/rules/workout-view";
import sessionsFr from "../../src/texts/sessions.fr.json";
import { reader } from "../../src/texts/texts";
import { compare } from "../comparison/compare";

const text: WatchText = reader(sessionsFr);

type Input =
  { provider: string; devices: (string | null)[] } | { workout: Workout; sensor: string | null; zone: string };

compare("watch-texts", (input: Input) => {
  if ("devices" in input) return input.devices.map((device) => watchSource(input.provider, device));
  const { workout, sensor, zone } = input;
  const block = watchBlockOf(workout, sensor);
  const view = workoutViewOf(workout, zone);
  const chart = heartRateChartRender(workout, zone);
  const stack = zoneStackOf(workout);
  const peak = chart && watchChartPeak(text, block, chart);
  return {
    line: watchLine(text, workout, view, block),
    heartRate: watchHeartRate(text, block),
    chart: chart && `svg.load-chart aria-label=${watchChartName(text, view, block, chart)}`,
    peak: peak && `title ${peak}`,
    stack: stack && zoneStackLabel(text, stack),
  };
});
