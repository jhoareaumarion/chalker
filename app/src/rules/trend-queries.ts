import { cardioDoseOf } from "./cardio-dose";
import { addDays, type Day, mondayOf } from "./days";
import type { Night } from "./night";
import { NIGHT_BANDS_BASELINE_NIGHTS, NIGHT_BANDS_RECENT_NIGHTS } from "./night-bands";
import { roundAwayFromZero } from "./round";
import type { Session } from "./session";
import { sessionLoadCounted, sessionLoadOf } from "./session-load";
import { compareText } from "./strings";
import {
  type LoadTrend,
  loadTrendCurrent,
  type NightGaps,
  type SleepWeek,
  trendsFirstDay,
  trendsLoad,
  trendsNights,
  trendsSleep,
} from "./trends";
import type { Workout } from "./workout";

// TrendQueries.cs and the page of the trends: what is read of the sessions, the workouts and the nights. Pages/Index and
// the page of the trends both read them here.

/** What the trends read of a session. */
export type LoadedSession = Pick<
  Session,
  "id" | "performedOn" | "isPlanned" | "rpe" | "durationSeconds" | "durationSource"
>;

/** What a linked workout gave a block of 7 days: its duration in the load of the session, or its cardio dose. */
export interface FromWatch {
  readonly day: Day;
  readonly provider: string;
  readonly inLoad: boolean;
  readonly inDose: boolean;
}

/** The day of the first done session up to today; null without any. */
export const trendQueriesFirstDone = (sessions: readonly LoadedSession[], today: Day): Day | null =>
  done(sessions, today)
    .map((s) => s.performedOn)
    .sort(compareText)[0] ?? null;

const done = (sessions: readonly LoadedSession[], today: Day) =>
  sessions.filter((s) => !s.isPlanned && s.performedOn <= today);

/**
 * The loads of the done sessions, and what the linked workouts gave, which the source line names. A linked workout counts
 * its duration with or without a watch app connected; `watch` says that one is, and only then is there a dose.
 */
export function trendQueriesLoad(
  sessions: readonly LoadedSession[],
  workouts: readonly Workout[],
  today: Day,
  watch: boolean,
): { readonly trend: LoadTrend; readonly watched: readonly FromWatch[] } {
  const first = trendsFirstDay(today);
  const watched: FromWatch[] = [];
  const counted = done(sessions, today)
    .filter((s) => s.performedOn >= first)
    .map((s) => {
      const workout = workouts.find((w) => w.sessionId === s.id);
      const duration = sessionLoadCounted(s.durationSeconds, s.durationSource, workout?.durationSeconds ?? null);
      const load = sessionLoadOf(s.rpe, duration?.seconds ?? null);
      const cardioDose = watch ? cardioDoseOf(workout?.zoneSeconds ?? null) : null;
      if (workout) {
        const inLoad = load !== null && duration?.origin === "watch";
        watched.push({ day: s.performedOn, provider: workout.provider, inLoad, inDose: cardioDose !== null });
      }
      return { performedOn: s.performedOn, load, cardioDose };
    });
  return { trend: trendsLoad(counted, today, trendQueriesFirstDone(sessions, today)), watched };
}

/** The nights that the bands read from a first day to today: older ones are left out. */
export function trendQueriesNightsSince(nights: readonly Night[], first: Day, today: Day): readonly Night[] {
  const since = addDays(first, -(NIGHT_BANDS_RECENT_NIGHTS + NIGHT_BANDS_BASELINE_NIGHTS));
  return nights.filter((n) => n.wakeDate > since && n.wakeDate <= today);
}

/** What the page of the trends shows. */
export interface TrendsPage {
  readonly load: LoadTrend;
  /** The watches behind the loads of the chart and the dose of the last 7 days. */
  readonly loadProviders: readonly string[];
  /** Null without a watch app, or while the bands are not active today. */
  readonly nights: readonly NightGaps[] | null;
  /** Last week first; empty without a watch app, or without enough nights. */
  readonly sleep: readonly SleepWeek[];
}

export function trendsPageOf(
  sessions: readonly LoadedSession[],
  workouts: readonly Workout[],
  nights: readonly Night[],
  today: Day,
  zone: string,
  watch: boolean,
): TrendsPage {
  const { trend, watched } = trendQueriesLoad(sessions, workouts, today, watch);
  const since = loadTrendCurrent(trend).start;
  const loadProviders = [
    ...new Set(watched.filter((w) => w.inLoad || (w.inDose && w.day >= since)).map((w) => w.provider)),
  ];
  if (!watch) return { load: trend, loadProviders, nights: null, sleep: [] };
  const read = trendQueriesNightsSince(nights, trendsFirstDay(today), today);
  const points = trendsNights(read, today);
  return {
    load: trend,
    loadProviders,
    nights: (points.at(-1)?.rmssd ?? null) === null ? null : points,
    sleep: trendsSleep(read, today, zone),
  };
}

/** A duration in whole hours and minutes. */
export interface HoursMinutes {
  readonly hours: number;
  readonly minutes: number;
}

/** To the nearest minute, as the trends and the home page write a duration. The card before a session rounds down. */
export function trendsPageHours(seconds: number): HoursMinutes {
  const minutes = roundAwayFromZero(seconds / 60);
  return { hours: Math.trunc(minutes / 60), minutes: minutes % 60 };
}

/** The 7 days from `first`, as the page names them: the first one without its month when the last has the same. */
export function trendsPageRange(first: Day): { readonly first: Day; readonly last: Day; readonly sameMonth: boolean } {
  const last = addDays(first, 6);
  return { first, last, sameMonth: first.slice(5, 7) === last.slice(5, 7) };
}

/** The first week of the sleep is last week, not one further back that had enough nights. */
export const trendsPageIsLastWeek = (monday: Day, today: Day): boolean => monday === addDays(mondayOf(today), -7);

/** The spread of the bedtimes: no hour under 60 minutes. */
export const trendsPageSpread = (minutes: number): HoursMinutes => ({
  hours: Math.trunc(minutes / 60),
  minutes: minutes % 60,
});

/** Minutes from midnight as a time of the day, "23:05". */
export function trendsPageClock(minutes: number): string {
  const two = (value: number) => String(value).padStart(2, "0");
  return `${two(Math.trunc(minutes / 60))}:${two(minutes % 60)}`;
}

/** The watches behind each card of the page, and behind the page: one may come several times. */
export function trendsPageSources(page: TrendsPage) {
  const nights = (page.nights ?? []).map((point) => point.provider).filter((provider) => provider !== null);
  const sleep = page.sleep.flatMap((week) => week.providers);
  return { load: page.loadProviders, nights, sleep, all: [...page.loadProviders, ...nights, ...sleep] };
}
