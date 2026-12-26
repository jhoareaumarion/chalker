import { cardioDoseOf } from "./cardio-dose";
import { roundAwayFromZero } from "./round";
import { trim } from "./strings";
import { WEARABLE_RECORD_POLAR } from "./wearable-record";
import { WORKOUT_PACE_UNITS, type WorkoutPace, workoutPaceOf } from "./workout-pace";

// Workout.cs: a workout recorded by a watch. What every provider gives comes first; the zones, the samples and the source
// of the heart rate come from some only, and are null otherwise.

/** The heart rate zones are numbered 1 to 5. */
export const WORKOUT_ZONES = 5;

/** The heart rate came from a chest strap. */
export const WORKOUT_CHEST = "chest";

/** The heart rate came from the optical sensor of the watch. */
export const WORKOUT_WRIST = "wrist";

export type HeartRateSource = typeof WORKOUT_CHEST | typeof WORKOUT_WRIST;

export const WORKOUT_HEART_RATE_STEP_SECONDS = 5;

export const WORKOUT_SPORT_MAX_LENGTH = 40;

export const WORKOUT_DEVICE_MAX_LENGTH = 64;

/** A heart rate outside of these is an artefact of the sensor. */
export const WORKOUT_MIN_HEART_RATE = 20;

export const WORKOUT_MAX_HEART_RATE = 250;

export interface Workout {
  readonly id: string;
  /** "polar" or "garmin". */
  readonly provider: string;
  /** The identifier of the workout at the provider. */
  readonly sourceId: string;
  /** The type of the common model: "running", "strength_training", "other"... */
  readonly sport: string;
  /** Instants in UTC. */
  readonly startsAt: string;
  readonly endsAt: string;
  /** As the watch measured it: shorter than from the start to the end when it was paused. */
  readonly durationSeconds: number;
  readonly averageHeartRate: number | null;
  readonly maximumHeartRate: number | null;
  readonly distanceMeters: number | null;
  /** The seconds in each of the five zones, zone 1 first, and their limits in bpm; the three are null together. */
  readonly zoneSeconds: readonly number[] | null;
  readonly zoneLowerLimits: readonly number[] | null;
  readonly zoneUpperLimits: readonly number[] | null;
  /** The mean heart rate of each step of 5 seconds from the start; null for a step without a sample. */
  readonly heartRate: readonly (number | null)[] | null;
  readonly heartRateSource: HeartRateSource | null;
  /** The model of the watch without its brand; null when unknown. */
  readonly device: string | null;
  /** The done session it is linked to. */
  readonly sessionId: string | null;
  /** The session it is never proposed to again. */
  readonly dismissedSessionId: string | null;
}

/** One zone as a provider gives it. */
export interface WorkoutZone {
  /** From 1. */
  readonly index: number;
  readonly lower: number | null;
  readonly upper: number | null;
  readonly seconds: number | null;
}

/** The workout linked to a session; null when it is already linked: one session per workout. */
export const workoutLink = (workout: Workout, sessionId: string): Workout | null =>
  workout.sessionId === null ? { ...workout, sessionId, dismissedSessionId: null } : null;

/** The workout taken off its session, and never proposed to it again; null when it was not linked. */
export const workoutUnlink = (workout: Workout): Workout | null =>
  workout.sessionId === null ? null : { ...workout, sessionId: null, dismissedSessionId: workout.sessionId };

/** The proposal is not made again to that session. Nothing changes for a linked workout. */
export const workoutDismiss = (workout: Workout, sessionId: string): Workout =>
  workout.sessionId === null ? { ...workout, dismissedSessionId: sessionId } : workout;

/** The sports a session can be created from: those that have a pace. */
export const WORKOUT_CARDIO_SPORTS: readonly string[] = Object.keys(WORKOUT_PACE_UNITS);

export const workoutIsCardio = ({ sport }: Pick<Workout, "sport">) => WORKOUT_CARDIO_SPORTS.includes(sport);

/** Only for a cardio sport with a distance. */
export const workoutPace = (workout: Workout): WorkoutPace | null =>
  workoutPaceOf(workout.sport, workout.distanceMeters, workout.durationSeconds);

/** Null without the zones. */
export const workoutCardioDose = (workout: Workout): number | null => cardioDoseOf(workout.zoneSeconds);

/**
 * The source of the heart rate to use: the choice of the athlete, else what the provider told, else the wrist for a Polar
 * workout with its details, once `noRrMeansWrist` is known to be true; else null, unknown.
 */
export function workoutSourceFor(
  workout: Workout,
  choice: string | null,
  noRrMeansWrist: boolean,
): HeartRateSource | null {
  const chosen = source(choice) ?? workout.heartRateSource;
  if (chosen !== null) return chosen;
  const detailed = workout.heartRate !== null || workout.zoneSeconds !== null;
  return noRrMeansWrist && workout.provider === WEARABLE_RECORD_POLAR && detailed ? WORKOUT_WRIST : null;
}

/** Not at the wrist, where a single artefact sets the maximum. */
export const workoutShowsMaximum = (source: string | null) => source !== WORKOUT_WRIST;

/** A workout of the common model. A heart rate that is not plausible, or a negative distance, is left out. */
export function workoutReceive(
  provider: string,
  sourceId: string,
  sport: string,
  startsAt: string,
  durationSeconds: number,
  averageHeartRate: number | null,
  maximumHeartRate: number | null,
  distanceMeters: number | null,
  newId: () => string,
): Workout {
  const duration = Math.max(0, durationSeconds);
  const start = Date.parse(startsAt);
  return {
    id: newId(),
    provider,
    sourceId,
    sport: sport.slice(0, WORKOUT_SPORT_MAX_LENGTH),
    startsAt: new Date(start).toISOString(),
    endsAt: new Date(start + duration * 1000).toISOString(),
    durationSeconds: duration,
    averageHeartRate: plausible(averageHeartRate),
    maximumHeartRate: plausible(maximumHeartRate),
    distanceMeters: distanceMeters !== null && distanceMeters >= 0 ? distanceMeters : null,
    zoneSeconds: null,
    zoneLowerLimits: null,
    zoneUpperLimits: null,
    heartRate: null,
    heartRateSource: null,
    device: null,
    sessionId: null,
    dismissedSessionId: null,
  };
}

/** The zones 1 to 5, kept only when all five are given, the first of each number; otherwise the workout has none. */
export function workoutSetZones(workout: Workout, zones: readonly WorkoutZone[]): Workout {
  const seconds: number[] = [];
  const lowers: number[] = [];
  const uppers: number[] = [];
  for (let index = 1; index <= WORKOUT_ZONES; index++) {
    const zone = zones.find((z) => z.index === index);
    const lower = plausible(zone?.lower ?? null);
    const upper = plausible(zone?.upper ?? null);
    if (zone === undefined || zone.seconds === null || zone.seconds < 0 || lower === null || upper === null) {
      return { ...workout, zoneSeconds: null, zoneLowerLimits: null, zoneUpperLimits: null };
    }
    seconds.push(zone.seconds);
    lowers.push(lower);
    uppers.push(upper);
  }
  return { ...workout, zoneSeconds: seconds, zoneLowerLimits: lowers, zoneUpperLimits: uppers };
}

/** With the zones of the same workout drawn again; the rest is kept. */
export const workoutTakeZones = (workout: Workout, drawn: Workout): Workout => ({
  ...workout,
  zoneSeconds: drawn.zoneSeconds,
  zoneLowerLimits: drawn.zoneLowerLimits,
  zoneUpperLimits: drawn.zoneUpperLimits,
});

export const workoutSetDevice = (workout: Workout, model: string | null): Workout => ({
  ...workout,
  device: model === null || trim(model) === "" ? null : model.slice(0, WORKOUT_DEVICE_MAX_LENGTH),
});

/**
 * With everything the common model gives from the same workout drawn again, a value that came late. The links of the
 * athlete stay, and so do the samples and their source, as in the C#.
 */
export const workoutRedraw = (workout: Workout, drawn: Workout): Workout =>
  workoutTakeZones(
    {
      ...workout,
      sport: drawn.sport,
      startsAt: drawn.startsAt,
      endsAt: drawn.endsAt,
      durationSeconds: drawn.durationSeconds,
      averageHeartRate: drawn.averageHeartRate,
      maximumHeartRate: drawn.maximumHeartRate,
      distanceMeters: drawn.distanceMeters,
      device: drawn.device,
    },
    drawn,
  );

/** With its samples, one every `recordingRateSeconds` from the start. */
export const workoutSetHeartRate = (
  workout: Workout,
  samples: readonly (number | null)[],
  recordingRateSeconds: number,
): Workout => ({ ...workout, heartRate: workoutEveryStep(samples, recordingRateSeconds) });

export const workoutSetHeartRateSource = (workout: Workout, given: string | null): Workout => ({
  ...workout,
  heartRateSource: source(given),
});

/**
 * The rounded mean of the samples in each step of 5 seconds, up to the step of the last sample; null for a step without a
 * valid one. Null when there is none at all, or without a rate.
 */
export function workoutEveryStep(
  samples: readonly (number | null)[],
  recordingRateSeconds: number,
): readonly (number | null)[] | null {
  if (recordingRateSeconds <= 0 || samples.every((sample) => plausible(sample) === null)) return null;
  const stepOf = (sample: number) => Math.trunc((sample * recordingRateSeconds) / WORKOUT_HEART_RATE_STEP_SECONDS);
  const steps = Array.from({ length: stepOf(samples.length - 1) + 1 }, () => ({ sum: 0, count: 0 }));
  samples.forEach((sample, i) => {
    const value = plausible(sample);
    const step = steps[stepOf(i)];
    if (value === null || step === undefined) return;
    step.sum += value;
    step.count++;
  });
  return steps.map(({ sum, count }) => (count === 0 ? null : roundAwayFromZero(sum / count)));
}

const plausible = (bpm: number | null) =>
  bpm !== null && bpm >= WORKOUT_MIN_HEART_RATE && bpm <= WORKOUT_MAX_HEART_RATE ? bpm : null;

const source = (given: string | null): HeartRateSource | null =>
  given === WORKOUT_CHEST || given === WORKOUT_WRIST ? given : null;
