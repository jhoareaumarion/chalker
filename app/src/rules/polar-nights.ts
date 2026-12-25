import type { Day } from "./days";
import { type JsonObject, jsonNumber, jsonObject, jsonOf, jsonText } from "./json-values";
import type { ReceivedSleep, SleepSample } from "./night-drawing";

// From a night of Polar's AccessLink to what night-drawing.ts takes. The site has no such rule: Open Wearables reads
// Polar for it, and gives nights of its own form. This one reads the same fields, so that the figures are the same.

/** What the app archives of a night: the two answers of Polar about it, each as it came. */
export interface PolarNight {
  readonly sleep: JsonObject;
  /** Its Nightly Recharge, with the RMSSD; null when Polar gives none. */
  readonly recharge: JsonObject | null;
}

/** The day that Polar files a night, or its recharge, under: its only identifier. Null when it is not a day. */
export function polarNightsDate(item: JsonObject | null): Day | null {
  const date = jsonText(item?.date);
  return date !== null && /^\d{4}-\d\d-\d\d$/.test(date) && !Number.isNaN(Date.parse(date)) ? date : null;
}

/** Null without its day, its start or its end. */
export function polarNightsRead({ sleep, recharge }: PolarNight): ReceivedSleep | null {
  const sourceId = polarNightsDate(sleep);
  const start = instant(sleep.sleep_start_time);
  const end = instant(sleep.sleep_end_time);
  if (sourceId === null || start === null || end === null) return null;
  return {
    sourceId,
    start,
    end,
    isNap: false,
    // From the start to the end, awake included, as the site has it.
    durationSeconds: null,
    // Polar's own samples of the RMSSD are not read by the site either: the mean of the night is Polar's.
    rmssd: [],
    heartRate: samples(sleep.heart_rate_samples, start),
    scoreRmssd: jsonNumber(recharge?.heart_rate_variability_avg),
    scoreHeartRate: jsonNumber(recharge?.heart_rate_avg),
  };
}

/** The same from the archive. */
export function polarNightsKept(data: string): PolarNight | null {
  const kept = jsonObject(jsonOf(data));
  const sleep = jsonObject(kept?.sleep);
  return sleep && { sleep, recharge: jsonObject(kept?.recharge) };
}

/** An instant with its offset, as written: without one, nothing says which instant it is. */
function instant(value: unknown): string | null {
  const text = jsonText(value);
  if (text === null || !/^\d{4}-\d\d-\d\dT\d\d:\d\d(:\d\d(\.\d+)?)?(Z|[+-]\d\d:\d\d)$/.test(text)) return null;
  return Number.isNaN(Date.parse(text)) ? null : text;
}

/** `{"23:41": 52}`: times on the clock of the start, those before it being of the next day. */
function samples(given: unknown, start: string): readonly SleepSample[] {
  const day = start.slice(0, 10);
  const offset = /(Z|[+-]\d\d:\d\d)$/.exec(start)?.[0];
  return Object.entries(jsonObject(given) ?? {}).flatMap(([time, given]) => {
    const value = jsonNumber(given);
    const at = Date.parse(`${day}T${time}${/^\d\d:\d\d$/.test(time) ? ":00" : ""}${offset}`);
    if (value === null || !/^\d\d:\d\d(:\d\d)?$/.test(time) || Number.isNaN(at)) return [];
    const next = time.slice(0, 5) < start.slice(11, 16) ? 86_400_000 : 0;
    return [{ at: new Date(at + next).toISOString(), value }];
  });
}
