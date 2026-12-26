import { addDays, type Day } from "./days";
import { localTime } from "./local-time";

// How long a brand keeps what it measured, and what that makes of the last reading (mockup #1127, screens 7 to 7c).

/** The brands that the phone reads itself. */
export type ReadBrand = "polar" | "withings";

interface Kept {
  /** The nights go first: Polar gives those of 28 days, and the workouts of 30. */
  readonly days: number;
  /** After how many days without a reading to warn. */
  readonly warnAfter: number;
}

/** Null for a brand that gives everything, however late it is read. */
const KEPT: Readonly<Record<ReadBrand, Kept | null>> = {
  polar: { days: 28, warnAfter: 21 },
  withings: null,
};

export interface ReadingLimit {
  /** The day from which to warn. */
  readonly warnOn: Day;
  /** The day before which to read again: from this one on, what is oldest is lost. */
  readonly before: Day;
}

/** What the last reading that reached its end makes; null when nothing can be lost, or before the first one. */
export function readingLimit(brand: ReadBrand, readAt: string | null, zone: string): ReadingLimit | null {
  const kept = KEPT[brand];
  if (kept === null || readAt === null) return null;
  const { day } = localTime(new Date(readAt), zone);
  return { warnOn: addDays(day, kept.warnAfter), before: addDays(day, kept.days) };
}

/** Days that could not be read, the first and the last. */
export interface MissedDays {
  readonly from: Day;
  readonly to: Day;
}

/** The days that a reading made now comes too late for; null when none is. */
export function readingLimitMissed(
  brand: ReadBrand,
  readAt: string | null,
  now: Date,
  zone: string,
): MissedDays | null {
  const kept = KEPT[brand];
  if (kept === null || readAt === null) return null;
  const from = localTime(new Date(readAt), zone).day;
  const to = addDays(localTime(now, zone).day, -kept.days);
  return to < from ? null : { from, to };
}
