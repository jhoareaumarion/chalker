import type { HeartRateChart } from "./heart-rate-chart";
import type { WatchBlock, ZoneStack } from "./watch-block";
import type { Workout } from "./workout";
import type { WorkoutView } from "./workout-view";

// ConnectedWatches.cs, WatchBlock.cs and _SessionCard.cshtml: the words around the figures of a watch.

/** A text of the site, by its key, its slots filled. */
export type WatchText = (
  key:
    | "Watch.Line"
    | "Watch.Line.Source"
    | "Watch.Source.chest"
    | "Watch.Source.wrist"
    | "Watch.HeartRate.Both"
    | "Watch.HeartRate.Average"
    | "Watch.HeartRate.Max"
    | "Watch.Chart"
    | "Watch.Chart.Said"
    | "Watch.Chart.Average"
    | "Watch.Chart.Max"
    | "Watch.Chart.Zones"
    | "Watch.Chart.Peak"
    | "Watch.Card"
    | "Watch.Card.Load"
    | "Watch.Card.Dose"
    | "Watch.Stack.Label"
    | "Watch.Stack.Zone",
  ...slots: string[]
) => string;

const BRANDS: Readonly<Record<string, string>> = { polar: "Polar", garmin: "Garmin", withings: "Withings" };

/** Where a record comes from: the brand, then the model when it is known, « Garmin Forerunner 265 ». */
export function watchSource(provider: string, device: string | null): string {
  const brand = Object.hasOwn(BRANDS, provider) ? BRANDS[provider] : provider;
  return device === null ? `${brand}` : `${brand} ${device.replace(/ (?=[0-9]+\n?$)/, "\u00a0")}`;
}

/** « 18 h 05 », in a sentence, of « 18:05 »: SpokenTime, whose format is a .NET one on the site. */
export function watchSpokenTime(
  text: (key: "Watch.Time", hour: string, minute: string) => string,
  start: string,
): string {
  const [hour = "", minute = ""] = start.split(":");
  return text("Watch.Time", String(Number(hour)), minute);
}

/** « Polar · ceinture cardio · 18:05 – 18:57 · 52 min ». */
export function watchLine(text: WatchText, workout: Workout, { start, end, minutes }: WorkoutView, block: WatchBlock) {
  const from = watchSource(workout.provider, workout.device);
  return block.source === null
    ? text("Watch.Line", from, start, end, String(minutes))
    : text("Watch.Line.Source", from, text(`Watch.Source.${block.source}`), start, end, String(minutes));
}

/** « Moyenne 131 bpm · max 184 bpm »; null when the watch gave neither. */
export function watchHeartRate(text: WatchText, { averageHeartRate, maximumHeartRate }: WatchBlock): string | null {
  if (averageHeartRate !== null && maximumHeartRate !== null) {
    return text("Watch.HeartRate.Both", String(averageHeartRate), String(maximumHeartRate));
  }
  if (averageHeartRate !== null) return text("Watch.HeartRate.Average", String(averageHeartRate));
  return maximumHeartRate === null ? null : text("Watch.HeartRate.Max", String(maximumHeartRate));
}

/** A time of a chart, « 8:05 » of "08:05:00". */
export const watchChartClock = (time: string): string => time.slice(0, 5).replace(/^0/, "");

/** What a screen reader says in place of the chart. */
export function watchChartName(
  text: WatchText,
  { start, end }: WorkoutView,
  { averageHeartRate, maximumHeartRate }: WatchBlock,
  chart: HeartRateChart,
): string {
  const span = text("Watch.Chart", start, end);
  const said: string[] = [];
  if (averageHeartRate !== null) said.push(text("Watch.Chart.Average", String(averageHeartRate)));
  if (maximumHeartRate !== null) {
    said.push(text("Watch.Chart.Max", String(maximumHeartRate), watchChartClock(chart.peak.time)));
  }
  const described = said.length > 0 ? text("Watch.Chart.Said", span, said.join(", ")) : `${span}.`;
  return chart.bands.length === 0 ? described : `${described} ${text("Watch.Chart.Zones")}`;
}

/** « Max 184 bpm, à 18:41 », on the highest point; null when it is not marked. */
export const watchChartPeak = (text: WatchText, { maximumHeartRate }: WatchBlock, chart: HeartRateChart) =>
  maximumHeartRate === null
    ? null
    : text("Watch.Chart.Peak", String(maximumHeartRate), watchChartClock(chart.peak.time));

/** The workout on the card of its session, « Montre · 52 min · charge 364 UA · dose cardio 126 ». */
export const watchCardLine = (text: WatchText, minutes: number | null, load: number | null, dose: number | null) =>
  [
    text("Watch.Card", String(minutes ?? 0)),
    ...(load === null ? [] : [text("Watch.Card.Load", String(load))]),
    ...(dose === null ? [] : [text("Watch.Card.Dose", String(dose))]),
  ].join(" · ");

/** « Temps par zone : Z1 13 min, Z2 21 min ». */
export const zoneStackLabel = (text: WatchText, { zones }: ZoneStack): string =>
  text(
    "Watch.Stack.Label",
    zones.map(({ number, minutes }) => text("Watch.Stack.Zone", String(number), String(minutes))).join(", "),
  );
