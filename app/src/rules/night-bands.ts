import { addDays, type Day, dayNumber } from "./days";
import { localTime } from "./local-time";
import type { Night } from "./night";
import { roundToEven } from "./round";
import { compareText } from "./strings";
import { WEARABLE_RECORD_GARMIN } from "./wearable-record";

// NightBands.cs: the last nights of an athlete against their own usual values (ADR 0061 section 5). The conventions are
// in docs/reference/session-preparation.md; changing the method needs an ADR.

/** What the nights suggest for the session of today. "none" is within the usual values or above: nothing is shown. */
export type NightSuggestion = "none" | "lighten" | "recover" | "lightenWod";

/** The recent nights against the usual ones, in ms or in bpm. */
export interface NightBand {
  /** The mean of the recent nights. */
  readonly value: number;
  /** Its gap to the baseline, as a fraction: -0.08 for -8 %. */
  readonly gap: number;
  /** The usual values: the mean of the baseline, half a standard deviation on each side. */
  readonly low: number;
  readonly high: number;
  /** How many standard deviations from the baseline, negative below; 0 when the baseline does not vary. */
  readonly deviations: number;
}

/** A night in minutes from noon of the day before waking up, so that 23:30 and 00:30 are an hour apart. */
export interface NightSpan {
  readonly wakeDate: Day;
  readonly bed: number;
  readonly wake: number;
}

/** The sleep of last night against the median of the nights before it. */
export interface LastNight {
  readonly seconds: number;
  readonly usualSeconds: number;
  readonly isShort: boolean;
  /** The last 7 nights, oldest first; null for a night without a duration. */
  readonly week: readonly (NightSpan | null)[];
  readonly usualBed: number;
  readonly usualWake: number;
}

export interface NightReading {
  readonly rmssd: NightBand;
  /** Null without enough nights of it. */
  readonly heartRate: NightBand | null;
  /** Null without a night today, or without enough nights before it. */
  readonly sleep: LastNight | null;
  readonly suggestion: NightSuggestion;
  readonly provider: string;
}

/** The bands are not active yet: how many nights of the provider they still need, at least one. */
export interface NightWait {
  readonly nights: number;
  readonly provider: string;
}

/** The last 7 nights, the one of today included. */
export const NIGHT_BANDS_RECENT_NIGHTS = 7;

/** The fewest of them with a value. */
export const NIGHT_BANDS_LEAST_RECENT = 4;

/** The nights before the recent ones. */
export const NIGHT_BANDS_BASELINE_NIGHTS = 28;

/** The fewest of them with a value. */
export const NIGHT_BANDS_LEAST_BASELINE = 14;

/** So many nights in a row without data start the baseline again. */
export const NIGHT_BANDS_BREAK_NIGHTS = 14;

export const NIGHT_BANDS_BAND_SD = 0.5;

export const NIGHT_BANDS_RECOVER_SD = 1;

/** A night under this share of the usual one is short. */
export const NIGHT_BANDS_SHORT_SHARE = 0.85;

/** A night under this is short whatever the usual one; not for Garmin, which overestimates sleep. */
export const NIGHT_BANDS_SHORT_SECONDS = 6 * 3600;

/** The reading of a day; null before the bands are active. `zone` is the one of the athlete, for the times of the nights. */
export function nightBandsRead(nights: readonly Night[], today: Day, zone = "UTC"): NightReading | null {
  const current = followedNights(nights, today);
  const { recent, baseline } = split(current, today);
  // The RMSSD is read on its log: its spread grows with it.
  const rmssd = band(recent, baseline, (n) => (n.meanRmssd === null ? null : Math.log(n.meanRmssd)), Math.exp);
  const provider = current[0]?.provider;
  if (rmssd === null || provider === undefined) return null;
  const sleep = lastNight(current, today, zone);
  return {
    rmssd,
    heartRate: band(
      recent,
      baseline,
      (n) => n.meanHeartRate,
      (value) => value,
    ),
    sleep,
    suggestion: suggestion(rmssd, sleep),
    provider,
  };
}

function suggestion({ deviations }: NightBand, sleep: LastNight | null): NightSuggestion {
  if (deviations < -NIGHT_BANDS_RECOVER_SD) return "recover";
  if (deviations < -NIGHT_BANDS_BAND_SD) return "lighten";
  return sleep?.isShort ? "lightenWod" : "none";
}

/** What is missing when `nightBandsRead` gives null, counted in nights with an RMSSD; null without any. */
export function nightBandsWait(nights: readonly Night[], today: Day): NightWait | null {
  const current = followedNights(nights, today).filter((n) => n.meanRmssd !== null);
  const provider = current[0]?.provider;
  if (provider === undefined) return null;
  const { recent, baseline } = split(current, today);
  const missing =
    Math.max(0, NIGHT_BANDS_LEAST_RECENT - recent.length) + Math.max(0, NIGHT_BANDS_LEAST_BASELINE - baseline.length);
  return missing === 0 ? null : { nights: missing, provider };
}

/**
 * The provider of the latest night; null without a night. When two watches gave it, the one with more nights in the
 * baseline, so that a new watch worn beside the old one starts nothing again.
 */
export const nightBandsFollowed = (nights: readonly Night[], today: Day): string | null =>
  followedNights(nights, today)[0]?.provider ?? null;

function split(current: readonly Night[], today: Day) {
  const recentFrom = addDays(today, 1 - NIGHT_BANDS_RECENT_NIGHTS);
  const baselineFrom = addDays(recentFrom, -NIGHT_BANDS_BASELINE_NIGHTS);
  return {
    recent: current.filter((n) => n.wakeDate >= recentFrom),
    baseline: current.filter((n) => n.wakeDate >= baselineFrom && n.wakeDate < recentFrom),
  };
}

/** The nights the bands read, latest first: those of the provider followed, back to the last change of watch or break. */
function followedNights(nights: readonly Night[], today: Day): readonly Night[] {
  const ordered = nights
    .filter((n) => n.wakeDate <= today)
    .sort((a, b) => compareText(b.wakeDate, a.wakeDate) || compareText(a.provider, b.provider));
  const latest = ordered.filter((n) => n.wakeDate === ordered[0]?.wakeDate);
  let best: { nights: readonly Night[]; baseline: number } | null = null;
  for (const { provider } of latest) {
    const kept = unbroken(ordered, provider, today);
    const baseline = split(kept, today).baseline.length;
    const better =
      !best || baseline > best.baseline || (baseline === best.baseline && kept.length > best.nights.length);
    if (better) best = { nights: kept, baseline };
  }
  return best?.nights ?? [];
}

function unbroken(ordered: readonly Night[], provider: string, today: Day): readonly Night[] {
  const mine = ordered.filter((n) => n.provider === provider);
  const dates = new Set(mine.map((n) => n.wakeDate));
  // A night that another watch recorded on a day this one has too is no change: they were worn together.
  const change = ordered.find((n) => n.provider !== provider && !dates.has(n.wakeDate))?.wakeDate;
  const kept: Night[] = [];
  let after = addDays(today, 1);
  for (const night of mine) {
    const missing = dayNumber(after) - dayNumber(night.wakeDate) - 1;
    if ((change !== undefined && night.wakeDate <= change) || missing >= NIGHT_BANDS_BREAK_NIGHTS) break;
    kept.push(night);
    after = night.wakeDate;
  }
  return kept;
}

function band(
  recent: readonly Night[],
  baseline: readonly Night[],
  value: (night: Night) => number | null,
  back: (value: number) => number,
): NightBand | null {
  const now = recent.map(value).filter((v) => v !== null);
  const before = baseline.map(value).filter((v) => v !== null);
  if (now.length < NIGHT_BANDS_LEAST_RECENT || before.length < NIGHT_BANDS_LEAST_BASELINE) return null;
  const mean = average(now);
  const usual = average(before);
  const sd = Math.sqrt(before.reduce((sum, v) => sum + (v - usual) * (v - usual), 0) / (before.length - 1));
  return {
    value: back(mean),
    gap: back(mean) / back(usual) - 1,
    low: back(usual - NIGHT_BANDS_BAND_SD * sd),
    high: back(usual + NIGHT_BANDS_BAND_SD * sd),
    deviations: sd > 0 ? (mean - usual) / sd : 0,
  };
}

const average = (values: readonly number[]) => values.reduce((sum, v) => sum + v, 0) / values.length;

/** The nights with a duration of the watch followed, latest first, and the usual duration of a day. */
export interface NightSleeps {
  readonly nights: readonly Night[];
  readonly usualSeconds: number;
}

/** What « À savoir » reads of the sleep (ADR 0070), in the app only; null without enough nights for a usual one. */
export function nightBandsSleeps(nights: readonly Night[], today: Day): NightSleeps | null {
  const slept = followedNights(nights, today).filter((n) => n.durationSeconds > 0);
  const before = baselineSleeps(slept, today);
  return before && { nights: slept, usualSeconds: median(before.map((n) => n.durationSeconds)) };
}

export const nightBandsIsShort = ({ provider, durationSeconds }: Night, usualSeconds: number): boolean =>
  durationSeconds < NIGHT_BANDS_SHORT_SHARE * usualSeconds ||
  (provider !== WEARABLE_RECORD_GARMIN && durationSeconds < NIGHT_BANDS_SHORT_SECONDS);

/** The nights the usual duration is read on; null when they are too few. */
function baselineSleeps(slept: readonly Night[], today: Day): readonly Night[] | null {
  const from = addDays(today, -NIGHT_BANDS_BASELINE_NIGHTS);
  const nights = slept.filter((n) => n.wakeDate < today && n.wakeDate >= from);
  return nights.length < NIGHT_BANDS_LEAST_BASELINE ? null : nights;
}

function lastNight(current: readonly Night[], today: Day, zone: string): LastNight | null {
  const slept = current.filter((n) => n.durationSeconds > 0);
  const last = slept.find((n) => n.wakeDate === today);
  const nights = baselineSleeps(slept, today);
  if (last === undefined || nights === null) return null;
  const seconds = last.durationSeconds;
  const usualSeconds = median(nights.map((n) => n.durationSeconds));
  const spans = nights.map((n) => spanOf(n, zone));
  return {
    seconds,
    usualSeconds,
    isShort: nightBandsIsShort(last, usualSeconds),
    week: Array.from({ length: NIGHT_BANDS_RECENT_NIGHTS }, (_, i) => {
      const day = addDays(today, i + 1 - NIGHT_BANDS_RECENT_NIGHTS);
      const night = slept.find((n) => n.wakeDate === day);
      return night ? spanOf(night, zone) : null;
    }),
    usualBed: median(spans.map((s) => s.bed)),
    usualWake: median(spans.map((s) => s.wake)),
  };
}

function spanOf(night: Night, zone: string): NightSpan {
  const minutes = roundToEven((Date.parse(night.endsAt) - Date.parse(night.startsAt)) / 60_000);
  const bed = bedtimeFromNoon(night, zone);
  return { wakeDate: night.wakeDate, bed, wake: bed + minutes };
}

/** The bedtime on the clock of the athlete, in minutes from noon. */
export function bedtimeFromNoon({ startsAt }: Night, zone: string): number {
  // Already in UTC: the charts read 56 days without a zone, and a zone is slow to look up.
  const time = zone === "UTC" ? startsAt.slice(11) : localTime(new Date(startsAt), zone).time;
  return (Number(time.slice(0, 2)) * 60 + Number(time.slice(3, 5)) + 720) % 1440;
}

/** The middle of whole numbers; the half of an even count is rounded down. */
export function median(values: readonly number[]): number {
  const sorted = values.toSorted((a, b) => a - b);
  const half = Math.trunc(sorted.length / 2);
  const high = sorted[half] ?? 0;
  return sorted.length % 2 === 1 ? high : Math.trunc(((sorted[half - 1] ?? 0) + high) / 2);
}
