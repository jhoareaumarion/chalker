import { addDays, type Day, mondayOf } from "./days";
import { compareText } from "./strings";

// Regularity.cs: the done sessions of this week, and the last complete weeks that met the target. Not a streak: a missed
// week lowers the count by one. `Regularity.MondayOf` is `mondayOf` (days.ts).

export const REGULARITY_WINDOW_WEEKS = 8;

export const REGULARITY_MIN_TARGET = 1;

export const REGULARITY_MAX_TARGET = 7;

export interface Regularity {
  /** The done sessions from Monday to today. */
  readonly thisWeek: number;
  /** The weekly target of the athlete, null for none. */
  readonly target: number | null;
  /** Whether each complete week of the window was met, oldest first; empty before a complete week. */
  readonly weeks: readonly boolean[];
}

/** The weeks that met the target. */
export const regularityMet = (regularity: Regularity) => regularity.weeks.filter((met) => met).length;

export const regularityTargetReached = ({ target, thisWeek }: Regularity) => target !== null && thisWeek >= target;

/**
 * From the days of the done sessions, one entry a session (those from the first Monday of the window on are enough), and
 * the day of the first one ever. Without a target, a week is met with one session.
 */
export function regularityOf(
  doneDates: readonly Day[],
  today: Day,
  target: number | null,
  firstDone: Day | null = null,
): Regularity {
  const monday = mondayOf(today);
  const first = firstDone ?? doneDates.toSorted(compareText)[0];
  const weeks: boolean[] = [];
  if (first !== undefined) {
    const from = mondayOf(first);
    for (let week = addDays(monday, -7 * REGULARITY_WINDOW_WEEKS); week < monday; week = addDays(week, 7)) {
      if (week < from) continue;
      const end = addDays(week, 7);
      weeks.push(doneDates.filter((day) => day >= week && day < end).length >= (target ?? 1));
    }
  }
  return { thisWeek: doneDates.filter((day) => day >= monday && day <= today).length, target, weeks };
}
