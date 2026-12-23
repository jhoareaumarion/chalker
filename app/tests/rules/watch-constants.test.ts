import * as weight from "../../src/rules/body-weight";
import * as nights from "../../src/rules/night-bands";
import * as regularity from "../../src/rules/regularity";
import * as trends from "../../src/rules/trends";
import { WEIGHT_OF_DAY_DAYS } from "../../src/rules/weight-of-day";
import { WEIGHT_SINCE_PR_THRESHOLD } from "../../src/rules/weight-since-pr";
import * as workout from "../../src/rules/workout";
import { WORKOUT_MATCHING_DEFAULT_DURATION, WORKOUT_MATCHING_MARGIN } from "../../src/rules/workout-matching";
import { WORKOUT_PACE_UNITS } from "../../src/rules/workout-pace";
import { compare } from "../comparison/compare";

const constants: Record<string, unknown> = {
  BodyWeight: { Withings: weight.BODY_WEIGHT_WITHINGS },
  BodyWeightInput: { MinKg: weight.BODY_WEIGHT_INPUT_MIN_KG, MaxKg: weight.BODY_WEIGHT_INPUT_MAX_KG },
  NightBands: {
    RecentNights: nights.NIGHT_BANDS_RECENT_NIGHTS,
    LeastRecent: nights.NIGHT_BANDS_LEAST_RECENT,
    BaselineNights: nights.NIGHT_BANDS_BASELINE_NIGHTS,
    LeastBaseline: nights.NIGHT_BANDS_LEAST_BASELINE,
    BreakNights: nights.NIGHT_BANDS_BREAK_NIGHTS,
    BandSd: nights.NIGHT_BANDS_BAND_SD,
    RecoverSd: nights.NIGHT_BANDS_RECOVER_SD,
    ShortShare: nights.NIGHT_BANDS_SHORT_SHARE,
    ShortSeconds: nights.NIGHT_BANDS_SHORT_SECONDS,
  },
  ReceivedValue: {
    Weight: weight.RECEIVED_VALUE_WEIGHT,
    FatMass: weight.RECEIVED_VALUE_FAT_MASS,
    MuscleMass: weight.RECEIVED_VALUE_MUSCLE_MASS,
  },
  Regularity: {
    WindowWeeks: regularity.REGULARITY_WINDOW_WEEKS,
    MinTarget: regularity.REGULARITY_MIN_TARGET,
    MaxTarget: regularity.REGULARITY_MAX_TARGET,
  },
  Sports: { Units: WORKOUT_PACE_UNITS, CardioSports: workout.WORKOUT_CARDIO_SPORTS },
  Trends: {
    Blocks: trends.TRENDS_BLOCKS,
    MeanBlocks: trends.TRENDS_MEAN_BLOCKS,
    SleepWeeks: trends.TRENDS_SLEEP_WEEKS,
    LeastSleepNights: trends.TRENDS_LEAST_SLEEP_NIGHTS,
  },
  WeightOfDay: { Days: WEIGHT_OF_DAY_DAYS },
  WeightSincePr: { Threshold: WEIGHT_SINCE_PR_THRESHOLD },
  Workout: {
    Chest: workout.WORKOUT_CHEST,
    Wrist: workout.WORKOUT_WRIST,
    Zones: workout.WORKOUT_ZONES,
    HeartRateStepSeconds: workout.WORKOUT_HEART_RATE_STEP_SECONDS,
    SportMaxLength: workout.WORKOUT_SPORT_MAX_LENGTH,
    DeviceMaxLength: workout.WORKOUT_DEVICE_MAX_LENGTH,
    MinHeartRate: workout.WORKOUT_MIN_HEART_RATE,
    MaxHeartRate: workout.WORKOUT_MAX_HEART_RATE,
  },
  WorkoutMatching: { DefaultDuration: WORKOUT_MATCHING_DEFAULT_DURATION, Margin: WORKOUT_MATCHING_MARGIN },
};

compare("watch-constants", ({ type }: { type: string }) => constants[type]);
