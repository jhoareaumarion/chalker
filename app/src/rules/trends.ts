import { addDays, type Day, dayNumber, mondayOf } from "./days";
import type { Night } from "./night";
import {
  bedtimeFromNoon,
  median,
  NIGHT_BANDS_BASELINE_NIGHTS,
  NIGHT_BANDS_LEAST_BASELINE,
  NIGHT_BANDS_LEAST_RECENT,
  NIGHT_BANDS_RECENT_NIGHTS,
  nightBandsFollowed,
  nightBandsRead,
} from "./night-bands";
import { roundAwayFromZero } from "./round";
import { compareText } from "./strings";

// Trends.cs: the load of the last 7 days against the mean of the 4 blocks of 7 days before, without a threshold, a risk
// or a label (ADR 0064 section 5); the gaps of the nights; the sleep by week. `Trends.MondayOf` is `mondayOf` (days.ts).

/** A done session as the trends read it: no load without a rating or a duration, no dose without zones. */
export interface TrendSession {
  readonly performedOn: Day;
  readonly load: number | null;
  readonly cardioDose: number | null;
}

/** 7 days from `start`. */
export interface LoadBlock {
  readonly start: Day;
  readonly load: number;
  /** How many of its done sessions have no load. */
  readonly unloaded: number;
  /** Null when none of its sessions has one. */
  readonly cardioDose: number | null;
}

export interface LoadTrend {
  /** Oldest first, the last 7 days last. */
  readonly blocks: readonly LoadBlock[];
  /** The mean of the 4 blocks before the last; null before the history goes back so far. */
  readonly mean: number | null;
}

/** The gaps of the nights on a day, as fractions; null before the bands are active. */
export interface NightGaps {
  readonly day: Day;
  readonly rmssd: number | null;
  readonly heartRate: number | null;
  readonly provider: string | null;
}

export interface SleepWeek {
  readonly monday: Day;
  readonly meanSeconds: number;
  /** The mean bedtime, in minutes from midnight for the athlete. */
  readonly bedtimeMinutes: number;
  /** The standard deviation of the bedtimes. */
  readonly spreadMinutes: number;
  readonly providers: readonly string[];
}

/** The last 7 nights, oldest first, of the watch the bands follow; null for a night without the value. */
export interface NightsWeek {
  readonly seconds: readonly (number | null)[];
  readonly rmssd: readonly (number | null)[];
  /** The median of the baseline; null without enough nights. */
  readonly usualSeconds: number | null;
  readonly provider: string;
}

/** The blocks drawn, the last 7 days included. */
export const TRENDS_BLOCKS = 8;

/** The blocks of the mean. */
export const TRENDS_MEAN_BLOCKS = 4;

export const TRENDS_SLEEP_WEEKS = 4;

/** The fewest nights of a week whose sleep is told. */
export const TRENDS_LEAST_SLEEP_NIGHTS = 3;

/** The first day of the charts. */
export const trendsFirstDay = (today: Day): Day => addDays(today, -7 * TRENDS_BLOCKS + 1);

/** `trend.Current`: the last 7 days. */
export function loadTrendCurrent(trend: LoadTrend): LoadBlock {
  const current = trend.blocks.at(-1);
  if (!current) throw new RangeError("A trend has blocks");
  return current;
}

/** The last 7 days against the mean, 0.4 for +40 %; null without a mean, or a mean of 0. */
export const loadTrendGap = (trend: LoadTrend): number | null =>
  trend.mean !== null && trend.mean > 0 ? loadTrendCurrent(trend).load / trend.mean - 1 : null;

/** The mean duration of the nights that have one; null under 4 of them. */
export function nightsWeekMeanSeconds(week: NightsWeek): number | null {
  const nights = week.seconds.filter((seconds) => seconds !== null);
  return nights.length >= NIGHT_BANDS_LEAST_RECENT ? roundAwayFromZero(average(nights)) : null;
}

/**
 * The loads of the done sessions up to today. There is a mean once `firstDone`, the day of the first done session ever,
 * is on or before the first of its blocks; a block without a session counts 0.
 */
export function trendsLoad(sessions: readonly TrendSession[], today: Day, firstDone: Day | null): LoadTrend {
  const first = trendsFirstDay(today);
  const blocks = Array.from({ length: TRENDS_BLOCKS }, (_, i): LoadBlock => {
    const block = sessions.filter(
      ({ performedOn: day }) =>
        day <= today && day >= first && Math.trunc((dayNumber(day) - dayNumber(first)) / 7) === i,
    );
    const doses = block.map((s) => s.cardioDose).filter((dose) => dose !== null);
    return {
      start: addDays(first, 7 * i),
      load: sum(block.map((s) => s.load ?? 0)),
      unloaded: block.filter((s) => s.load === null).length,
      cardioDose: doses.length > 0 ? sum(doses) : null,
    };
  });
  const before = blocks.slice(TRENDS_BLOCKS - 1 - TRENDS_MEAN_BLOCKS, TRENDS_BLOCKS - 1);
  const known = firstDone !== null && before[0] !== undefined && firstDone <= before[0].start;
  return { blocks, mean: known ? average(before.map((block) => block.load)) : null };
}

/** One point a day of the charts, each as the bands read it that day. */
export function trendsNights(nights: readonly Night[], today: Day): readonly NightGaps[] {
  return Array.from({ length: 7 * TRENDS_BLOCKS }, (_, i) => {
    const day = addDays(trendsFirstDay(today), i);
    const reading = nightBandsRead(nights, day);
    return {
      day,
      rmssd: reading?.rmssd.gap ?? null,
      heartRate: reading?.heartRate?.gap ?? null,
      provider: reading?.provider ?? null,
    };
  });
}

/** Null without a night of the watch that the bands follow in the last 7. */
export function trendsLastNights(nights: readonly Night[], today: Day): NightsWeek | null {
  const provider = nightBandsFollowed(nights, today);
  if (provider === null) return null;
  const mine = new Map<Day, Night>();
  for (const night of nights) {
    if (night.provider === provider && night.wakeDate <= today && !mine.has(night.wakeDate)) {
      mine.set(night.wakeDate, night);
    }
  }
  const first = addDays(today, 1 - NIGHT_BANDS_RECENT_NIGHTS);
  const week = Array.from({ length: NIGHT_BANDS_RECENT_NIGHTS }, (_, i) => mine.get(addDays(first, i)) ?? null);
  if (week.every((night) => night === null)) return null;
  const from = addDays(first, -NIGHT_BANDS_BASELINE_NIGHTS);
  const usual = [...mine.values()]
    .filter((n) => n.wakeDate >= from && n.wakeDate < first && n.durationSeconds > 0)
    .map((n) => n.durationSeconds);
  return {
    seconds: week.map((night) => (night && night.durationSeconds > 0 ? night.durationSeconds : null)),
    rmssd: week.map((night) => night?.meanRmssd ?? null),
    usualSeconds: usual.length >= NIGHT_BANDS_LEAST_BASELINE ? median(usual) : null,
    provider,
  };
}

/**
 * The sleep of the 4 full weeks before this one, last week first, without those of fewer than 3 nights. Of two watches
 * worn the same night, the one the bands follow counts.
 */
export function trendsSleep(nights: readonly Night[], today: Day, zone: string): readonly SleepWeek[] {
  const thisMonday = mondayOf(today);
  const all = nights.filter((n) => n.durationSeconds > 0 && n.wakeDate < thisMonday);
  const followed = nightBandsFollowed(all, addDays(thisMonday, -1));
  const byDay = new Map<Day, Night>();
  for (const night of all) {
    const other = byDay.get(night.wakeDate);
    if (!other || preferred(night, other, followed) < 0) byDay.set(night.wakeDate, night);
  }
  return Array.from({ length: TRENDS_SLEEP_WEEKS }, (_, i) => addDays(thisMonday, -7 * (i + 1))).flatMap((monday) => {
    const week = [...byDay.values()].filter((n) => mondayOf(n.wakeDate) === monday);
    return week.length < TRENDS_LEAST_SLEEP_NIGHTS ? [] : [sleepWeek(monday, week, zone)];
  });
}

/** Below 0 when `a` comes before `b`; 0 keeps the first given. */
const preferred = (a: Night, b: Night, followed: string | null) =>
  Number(b.provider === followed) - Number(a.provider === followed) || compareText(a.provider, b.provider);

function sleepWeek(monday: Day, week: readonly Night[], zone: string): SleepWeek {
  const bedtimes = week.map((n) => bedtimeFromNoon(n, zone));
  const mean = average(bedtimes);
  const spread = Math.sqrt(sum(bedtimes.map((bedtime) => (bedtime - mean) * (bedtime - mean))) / bedtimes.length);
  return {
    monday,
    meanSeconds: roundAwayFromZero(average(week.map((n) => n.durationSeconds))),
    bedtimeMinutes: (roundAwayFromZero(mean) + 720) % 1440,
    spreadMinutes: roundAwayFromZero(spread),
    providers: [...new Set(week.map((n) => n.provider))],
  };
}

const sum = (values: readonly number[]) => values.reduce((total, value) => total + value, 0);

const average = (values: readonly number[]) => sum(values) / values.length;
