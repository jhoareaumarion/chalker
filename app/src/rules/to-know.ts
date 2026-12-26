import { addDays, type Day } from "./days";
import { Decimal } from "./decimal";
import { MUSCLE_FATIGUE_THRESHOLDS } from "./muscle-fatigue";
import type { Night } from "./night";
import { NIGHT_BANDS_RECENT_NIGHTS, type NightReading, nightBandsIsShort, nightBandsSleeps } from "./night-bands";
import { nightPrepFindings } from "./night-prep";
import { type SessionPart, sessionPartCanBeWarmup } from "./session";
import { type SessionMap, sessionMapLevelsOf } from "./session-map";
import { type MuscleScores, muscleScoreOf, sessionMusclesLevels } from "./session-muscles";
import { type LoadTrend, loadTrendCurrent, loadTrendGap, TRENDS_MEAN_BLOCKS } from "./trends";

// « À savoir » before a session (ADR 0070 section 2), in the app only. The values are conventions, not measurements:
// docs/reference/session-preparation.md. No finding changes the session.

export const TO_KNOW_MOST = 2;

/** The most muscles the title of their finding names. */
export const TO_KNOW_TITLE_MUSCLES = 2;

/** How far above the mean of the blocks before the last 7 days are to be said, in percent. */
export const TO_KNOW_LOAD_ABOVE_PERCENT = 20;

/** So many of the last nights with a duration are looked at for the short ones. */
export const TO_KNOW_NIGHTS = 4;

/** The fewest short ones among them to be said. */
export const TO_KNOW_SHORT_NIGHTS = 3;

/** How many standard deviations above the baseline the heart rate of the nights is to be further than, to be said. */
export const TO_KNOW_HEART_RATE_SD = 1;

/** Muscles of a high estimated fatigue that the plan works, and the movements of the plan that work them. */
export interface TiredMuscles {
  readonly kind: "muscles";
  /** In the order of the muscles of the map. */
  readonly muscles: readonly string[];
  /** Those the title names: all of them when few enough, else those of the highest fatigue, the highest first. */
  readonly title: readonly string[];
  /** Ids, as few as name every muscle. */
  readonly movements: readonly string[];
}

/** The last 7 days above each of the blocks before. */
export interface HeavyWeek {
  readonly kind: "load";
  readonly load: number;
  /** Against the mean of the blocks before, 0.34 for +34 %. */
  readonly gap: number;
}

/** Short nights among the last ones. */
export interface ShortNights {
  readonly kind: "shortNights";
  /** The sleep of each short one, oldest first. */
  readonly seconds: readonly number[];
  readonly usualSeconds: number;
}

/** The heart rate of the last 7 nights well above the baseline, in bpm. */
export interface FastHeart {
  readonly kind: "heartRate";
  readonly value: number;
  /** The usual values. */
  readonly low: number;
  readonly high: number;
}

export type ToKnow = TiredMuscles | ShortNights | HeavyWeek | FastHeart;

/** What the nights of a watch say on a day; `reading` is null before the bands are active. */
export interface ToKnowNights {
  readonly reading: NightReading | null;
  readonly shortNights: ShortNights | null;
}

/** What the athlete's history says on a day, whatever is planned. */
export interface ToKnowHistory {
  /** The estimated fatigue of each muscle (ADR 0036). */
  readonly fatigue: MuscleScores;
  readonly load: LoadTrend;
}

/**
 * The findings of a plan, the first two in the order of the ADR: muscles, short nights, load of the week, nocturnal
 * heart rate. The short nights are left out when « Pourquoi » already says that last night was short, whatever decided
 * the suggestion: see `toKnowLastNight`. Nothing of the nights before the bands are active.
 */
export function toKnowOf(
  plan: readonly SessionPart[],
  map: SessionMap,
  { fatigue, load }: ToKnowHistory,
  muscles: readonly string[],
  { reading, shortNights }: ToKnowNights,
): readonly ToKnow[] {
  return [
    toKnowMuscles(plan, map, fatigue, muscles),
    reading && !lastNightSaidShort(reading) ? shortNights : null,
    toKnowLoad(load),
    reading && toKnowHeartRate(reading),
  ]
    .filter((finding) => finding !== null)
    .slice(0, TO_KNOW_MOST);
}

/** The count of short nights that joins the finding of last night, when that finding says it was short. */
export function toKnowLastNight({ reading, shortNights }: ToKnowNights): number | null {
  return reading && shortNights && lastNightSaidShort(reading) ? shortNights.seconds.length : null;
}

const lastNightSaidShort = (reading: NightReading) => nightPrepFindings(reading).some(({ place }) => place === "short");

/**
 * The short nights, against the usual duration of `NightBands`, among the last 4 that have one, of the last 7 dates and
 * of the watch followed; null under 3, or without 4 such nights.
 */
export function toKnowShortNights(nights: readonly Night[], today: Day): ShortNights | null {
  const slept = nightBandsSleeps(nights, today);
  if (slept === null) return null;
  const since = addDays(today, 1 - NIGHT_BANDS_RECENT_NIGHTS);
  const last = slept.nights.filter((n) => n.wakeDate >= since).slice(0, TO_KNOW_NIGHTS);
  if (last.length < TO_KNOW_NIGHTS) return null;
  const short = last.filter((n) => nightBandsIsShort(n, slept.usualSeconds));
  return short.length < TO_KNOW_SHORT_NIGHTS
    ? null
    : {
        kind: "shortNights",
        seconds: short.map((n) => n.durationSeconds).reverse(),
        usualSeconds: slept.usualSeconds,
      };
}

/** The heart rate of the nights when it is above its usual values by more than 1 SD; a lower one is not said. */
export function toKnowHeartRate({ heartRate }: NightReading): FastHeart | null {
  // To the precision of the numbers: exactly 1 SD is not above it.
  if (heartRate === null || heartRate.deviations <= TO_KNOW_HEART_RATE_SD + 1e-9) return null;
  const { value, low, high } = heartRate;
  return { kind: "heartRate", value, low, high };
}

/**
 * The muscles whose fatigue is high and that a movement of the plan lists as principal or secondary; its warm-ups are
 * left out, as in the maps. Null without any.
 */
export function toKnowMuscles(
  plan: readonly SessionPart[],
  map: SessionMap,
  fatigue: MuscleScores,
  muscles: readonly string[],
): TiredMuscles | null {
  const tired = sessionMusclesLevels(fatigue, MUSCLE_FATIGUE_THRESHOLDS, muscles)?.principal ?? [];
  const worked = planned(plan, map.withWarmups).map((id) => {
    const levels = sessionMapLevelsOf(map, id);
    const principal = tired.filter((m) => levels?.principal.includes(m));
    const all = tired.filter((m) => principal.includes(m) || levels?.secondary.includes(m));
    return { id, principal, all };
  });
  const named = muscles.filter((m) => worked.some((movement) => movement.all.includes(m)));
  if (named.length === 0) return null;

  // Those that work them as principal first, each only for a muscle that none before it names.
  const movements: string[] = [];
  const covered = new Set<string>();
  for (const { id, all } of worked.toSorted(
    (a, b) => Number(b.principal.length > 0) - Number(a.principal.length > 0),
  )) {
    if (all.every((m) => covered.has(m))) continue;
    movements.push(id);
    for (const muscle of all) covered.add(muscle);
  }
  return { kind: "muscles", muscles: named, title: titled(named, fatigue), movements };
}

/** Equal fatigues keep the order of the map, so that the title is the same from one opening to the next. */
function titled(named: readonly string[], fatigue: MuscleScores): readonly string[] {
  if (named.length <= TO_KNOW_TITLE_MUSCLES) return named;
  // Rounded as for the levels: shares such as thirds are not exact in decimal.
  const of = (muscle: string) => muscleScoreOf(fatigue, muscle).round(6, "toEven");
  return named.toSorted((a, b) => of(b).compare(of(a))).slice(0, TO_KNOW_TITLE_MUSCLES);
}

/** The movements of a plan, once each and in its order, without its warm-ups. */
function planned(parts: readonly SessionPart[], withWarmups: boolean): readonly string[] {
  const lines = parts.flatMap((part) => {
    const skips = withWarmups && sessionPartCanBeWarmup(part);
    if (skips && part.isWarmup) return [];
    const all = part.type === "strength" ? part.sets : part.movements;
    return all.filter((line) => !skips || !line.isWarmup);
  });
  return [...new Set(lines.map((line) => line.movementId))];
}

/**
 * The last 7 days, when above each of the blocks before and far enough above their mean. Null before the history holds
 * those blocks, or when a session of one of them has no load: the usual would read too low.
 */
export function toKnowLoad(trend: LoadTrend): HeavyWeek | null {
  const gap = loadTrendGap(trend);
  const before = trend.blocks.slice(-1 - TRENDS_MEAN_BLOCKS, -1);
  const { load } = loadTrendCurrent(trend);
  if (gap === null || before.some((block) => block.unloaded > 0 || block.load >= load)) return null;
  // In decimal: 20 % above, to the unit of load, is above.
  const total = before.reduce((sum, block) => sum + block.load, 0);
  const least = Decimal.of(total).times(100 + TO_KNOW_LOAD_ABOVE_PERCENT);
  return Decimal.of(load)
    .times(100 * before.length)
    .lessThan(least)
    ? null
    : { kind: "load", load, gap };
}
