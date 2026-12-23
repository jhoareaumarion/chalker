import type { Day } from "./days";
import { localTime } from "./local-time";
import { type Night, nightDraw } from "./night";
import { roundToEven } from "./round";
import { WORKOUT_MAX_HEART_RATE, WORKOUT_MIN_HEART_RATE } from "./workout";

// NightDrawing.cs: from the sleep sessions of a watch to a night. Reading them in the answer of a provider belongs to the
// reader of each one.

/** What a provider gives of a sleep session; null for what it does not give. */
export interface ReceivedSleep {
  readonly sourceId: string;
  readonly start: string;
  readonly end: string;
  readonly isNap: boolean;
  readonly durationSeconds: number | null;
  readonly rmssd: readonly SleepSample[];
  readonly heartRate: readonly SleepSample[];
  /** The values that the provider gives for the whole night, used when there is no sample. */
  readonly scoreRmssd: number | null;
  readonly scoreHeartRate: number | null;
}

export interface SleepSample {
  readonly at: string;
  readonly value: number;
}

export interface SleepSession {
  readonly sourceId: string;
  readonly start: string;
  readonly end: string;
  readonly durationSeconds: number;
  readonly rmssd: readonly number[];
  readonly heartRate: readonly number[];
  readonly scoreRmssd: number | null;
  readonly scoreHeartRate: number | null;
}

const TWO_DAYS = 2 * 86_400;

/** The samples taken during the session, and the values that are plausible; null for a nap or a session that ends before
 * it starts. */
export function nightDrawingRead(sleep: ReceivedSleep): SleepSession | null {
  const start = Date.parse(sleep.start);
  const end = Date.parse(sleep.end);
  if (sleep.isNap || end < start) return null;
  const during = (samples: readonly SleepSample[]) =>
    samples
      .filter(({ at }) => Date.parse(at) >= start && Date.parse(at) <= end)
      .map(({ value }) => value)
      .filter(Number.isFinite);
  const given = sleep.durationSeconds;
  return {
    sourceId: sleep.sourceId,
    start: sleep.start,
    end: sleep.end,
    durationSeconds: roundToEven(given !== null && given >= 0 && given <= TWO_DAYS ? given : (end - start) / 1000),
    rmssd: during(sleep.rmssd).filter((value) => value > 0),
    heartRate: during(sleep.heartRate).filter(
      (value) => value >= WORKOUT_MIN_HEART_RATE && value <= WORKOUT_MAX_HEART_RATE,
    ),
    scoreRmssd: score(sleep.scoreRmssd),
    scoreHeartRate: score(sleep.scoreHeartRate),
  };
}

const score = (value: number | null) => (value !== null && Number.isFinite(value) && value > 0 ? value : null);

/** The day the athlete woke up, in their time zone: the sessions that end the same day are one night. */
export const nightDrawingWakeDate = (session: SleepSession, zone: string): Day =>
  localTime(new Date(session.end), zone).day;

/** The night of the sessions that end the same day, one at least: the sum of the sleep, the means over all of them. */
export function nightDrawingDraw(
  provider: string,
  wakeDate: Day,
  sessions: readonly SleepSession[],
  newId: () => string,
): Night {
  const starts = sessions.map((s) => Date.parse(s.start));
  const ends = sessions.map((s) => Date.parse(s.end));
  return nightDraw(
    provider,
    wakeDate,
    sessions.map((s) => s.sourceId),
    new Date(Math.min(...starts)).toISOString(),
    new Date(Math.max(...ends)).toISOString(),
    sessions.reduce((sum, s) => sum + s.durationSeconds, 0),
    average(sessions.flatMap((s) => s.rmssd)) ?? sessions.find((s) => s.scoreRmssd !== null)?.scoreRmssd ?? null,
    average(sessions.flatMap((s) => s.heartRate)) ??
      sessions.find((s) => s.scoreHeartRate !== null)?.scoreHeartRate ??
      null,
    newId,
  );
}

const average = (values: readonly number[]) =>
  values.length === 0 ? null : values.reduce((sum, value) => sum + value, 0) / values.length;
