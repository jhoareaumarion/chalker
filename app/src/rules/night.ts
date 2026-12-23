import type { Day } from "./days";
import { compareText } from "./strings";
import { WORKOUT_MAX_HEART_RATE, WORKOUT_MIN_HEART_RATE } from "./workout";

// Night.cs: a night of sleep recorded by a watch, one per provider and day of waking up. Naps are not nights.

export interface Night {
  readonly id: string;
  /** "polar" or "garmin". */
  readonly provider: string;
  /** The day the athlete woke up, in their time zone. */
  readonly wakeDate: Day;
  /** The sleep sessions of the provider it is made of: several for a split night. */
  readonly sourceIds: readonly string[];
  /** Instants in UTC: the first start and the last end. */
  readonly startsAt: string;
  readonly endsAt: string;
  /** The sleep as the provider measured it. */
  readonly durationSeconds: number;
  /** In ms; null when the provider gives none. */
  readonly meanRmssd: number | null;
  /** In bpm; null when the provider gives none. */
  readonly meanHeartRate: number | null;
}

export const nightDraw = (
  provider: string,
  wakeDate: Day,
  sourceIds: readonly string[],
  startsAt: string,
  endsAt: string,
  durationSeconds: number,
  meanRmssd: number | null,
  meanHeartRate: number | null,
  newId: () => string,
): Night => ({
  id: newId(),
  provider,
  wakeDate,
  ...drawn(sourceIds, startsAt, endsAt, durationSeconds, meanRmssd, meanHeartRate),
});

/** The same night drawn again: what the provider says now takes the place of what was drawn. */
export const nightRedraw = (
  night: Night,
  sourceIds: readonly string[],
  startsAt: string,
  endsAt: string,
  durationSeconds: number,
  meanRmssd: number | null,
  meanHeartRate: number | null,
): Night => ({ ...night, ...drawn(sourceIds, startsAt, endsAt, durationSeconds, meanRmssd, meanHeartRate) });

/** A value that is not plausible is left out. */
const drawn = (
  sourceIds: readonly string[],
  startsAt: string,
  endsAt: string,
  durationSeconds: number,
  rmssd: number | null,
  heartRate: number | null,
) => ({
  sourceIds: sourceIds.toSorted(compareText),
  startsAt: new Date(startsAt).toISOString(),
  endsAt: new Date(endsAt).toISOString(),
  durationSeconds: Math.max(0, durationSeconds),
  meanRmssd: rmssd !== null && rmssd > 0 && Number.isFinite(rmssd) ? rmssd : null,
  meanHeartRate:
    heartRate !== null && heartRate >= WORKOUT_MIN_HEART_RATE && heartRate <= WORKOUT_MAX_HEART_RATE ? heartRate : null,
});
