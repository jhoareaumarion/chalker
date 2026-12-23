import { addDays, type Day, mondayOf } from "./days";
import type { Night } from "./night";
import { type NightBand, type NightReading, type NightWait, nightBandsRead, nightBandsWait } from "./night-bands";
import { REGULARITY_WINDOW_WEEKS, type Regularity, regularityOf } from "./regularity";
import { type LoadedSession, trendQueriesFirstDone, trendQueriesLoad, trendQueriesNightsSince } from "./trend-queries";
import { type LoadTrend, loadTrendCurrent, type NightsWeek, TRENDS_MEAN_BLOCKS, trendsLastNights } from "./trends";
import type { Workout } from "./workout";

// Forme.cs, and LoadForme of Pages/Index.cshtml.cs: what the four tiles of the home page read. Nothing is stored.

export interface Forme {
  readonly regularity: Regularity;
  readonly load: LoadTrend;
  /** A watch app is connected; without one, only the two first tiles show. */
  readonly watch: boolean;
  /** Null before the bands are active: `wait` then says how many nights are missing. */
  readonly reading: NightReading | null;
  readonly wait: NightWait | null;
  readonly nights: NightsWeek | null;
  /** The watches behind the tiles, for the source line; one may come several times. */
  readonly providers: readonly string[];
}

/** Null before the first done session: the section is left out. */
export function formeOf(
  sessions: readonly LoadedSession[],
  workouts: readonly Workout[],
  nights: readonly Night[],
  today: Day,
  target: number | null,
  watch: boolean,
): Forme | null {
  const first = trendQueriesFirstDone(sessions, today);
  if (first === null) return null;
  const from = addDays(mondayOf(today), -7 * REGULARITY_WINDOW_WEEKS);
  const dates = sessions
    .filter((s) => !s.isPlanned && s.performedOn >= from && s.performedOn <= today)
    .map((s) => s.performedOn);
  const regularity = regularityOf(dates, today, target, first);
  const { trend: load, watched } = trendQueriesLoad(sessions, workouts, today, watch);
  const since = addDays(loadTrendCurrent(load).start, -7 * TRENDS_MEAN_BLOCKS);
  const providers = watched.filter((w) => w.inLoad && w.day >= since).map((w) => w.provider);
  if (!watch) return { regularity, load, watch, reading: null, wait: null, nights: null, providers };
  const read = trendQueriesNightsSince(nights, today, today);
  const reading = nightBandsRead(read, today);
  const week = trendsLastNights(read, today);
  return {
    regularity,
    load,
    watch,
    reading,
    wait: reading ? null : nightBandsWait(read, today),
    nights: week,
    providers: [...providers, ...[reading?.provider, week?.provider].filter((p) => p !== undefined)],
  };
}

/** Where the mean of the recent nights is against the usual values: what the tile says, without a judgement. */
export const formePlace = ({ value, low, high }: NightBand): "under" | "in" | "over" =>
  value < low ? "under" : value > high ? "over" : "in";
