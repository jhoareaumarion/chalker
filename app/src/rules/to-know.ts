import { Decimal } from "./decimal";
import { MUSCLE_FATIGUE_THRESHOLDS } from "./muscle-fatigue";
import { type SessionPart, sessionPartCanBeWarmup } from "./session";
import { type SessionMap, sessionMapLevelsOf } from "./session-map";
import { type MuscleScores, sessionMusclesLevels } from "./session-muscles";
import { type LoadTrend, loadTrendCurrent, loadTrendGap, TRENDS_MEAN_BLOCKS } from "./trends";

// « À savoir » before a session (ADR 0070 section 2), in the app only. The values are conventions, not measurements:
// docs/reference/session-preparation.md. No finding changes the session.

export const TO_KNOW_MOST = 2;

/** How far above the mean of the blocks before the last 7 days are to be said, in percent. */
export const TO_KNOW_LOAD_ABOVE_PERCENT = 20;

/** Muscles of a high estimated fatigue that the plan works, and the movements of the plan that work them. */
export interface TiredMuscles {
  readonly kind: "muscles";
  /** In the order of the muscles of the map. */
  readonly muscles: readonly string[];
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

export type ToKnow = TiredMuscles | HeavyWeek;

/** What the athlete's history says on a day, whatever is planned. */
export interface ToKnowHistory {
  /** The estimated fatigue of each muscle (ADR 0036). */
  readonly fatigue: MuscleScores;
  readonly load: LoadTrend;
}

/**
 * The findings of a plan, the first two in the order of the ADR: muscles, short nights (#1258), load of the week,
 * nocturnal heart rate (#1258).
 */
export function toKnowOf(
  plan: readonly SessionPart[],
  map: SessionMap,
  { fatigue, load }: ToKnowHistory,
  muscles: readonly string[],
): readonly ToKnow[] {
  return [toKnowMuscles(plan, map, fatigue, muscles), toKnowLoad(load)]
    .filter((finding) => finding !== null)
    .slice(0, TO_KNOW_MOST);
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
  return { kind: "muscles", muscles: named, movements };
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
