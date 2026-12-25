import type { Day } from "./days";
import { type JsonObject, jsonList, jsonNumber, jsonObject, jsonOf, jsonText } from "./json-values";
import { roundToEven } from "./round";
import { WEARABLE_RECORD_POLAR } from "./wearable-record";
import {
  WORKOUT_CHEST,
  type Workout,
  workoutReceive,
  workoutSetHeartRate,
  workoutSetHeartRateSource,
  workoutSetZones,
} from "./workout";
import { workoutMatchingStart } from "./workout-matching";

// PolarWorkouts.cs: from an exercise of Polar's AccessLink to a workout. A field missing or of the wrong shape is left
// out: only an exercise without a duration gives no workout.

/** AccessLink's sample type of the heart rate, in bpm. */
export const POLAR_WORKOUTS_HEART_RATE_SAMPLES = "0";

/** AccessLink's sample type of the RR intervals, in ms: recorded only with a chest strap. */
export const POLAR_WORKOUTS_RR_INTERVAL_SAMPLES = "11";

/** The workout of an exercise as it was archived, a JSON text; null when it has no duration or is not JSON. */
export function polarWorkoutsDraw(
  data: string,
  sourceId: string,
  startsAt: string,
  newId: () => string,
): Workout | null {
  const exercise = jsonObject(jsonOf(data));
  const duration = seconds(exercise?.duration);
  if (exercise === null || duration === null) return null;

  const heartRate = jsonObject(exercise.heart_rate);
  let workout = workoutReceive(
    WEARABLE_RECORD_POLAR,
    sourceId,
    polarWorkoutsSport(jsonText(exercise.sport), jsonText(exercise.detailed_sport_info)),
    startsAt,
    duration,
    whole(heartRate?.average),
    whole(heartRate?.maximum),
    whole(exercise.distance),
    newId,
  );

  const zones = jsonList(exercise.heart_rate_zones);
  if (zones !== null) {
    workout = workoutSetZones(
      workout,
      objects(zones).map((zone) => ({
        // AccessLink numbers them from 0.
        index: (whole(zone.index) ?? -1) + 1,
        lower: whole(either(zone, "lower-limit", "lower_limit")),
        upper: whole(either(zone, "upper-limit", "upper_limit")),
        seconds: seconds(either(zone, "in-zone", "in_zone")),
      })),
    );
  }

  const samples = objects(jsonList(exercise.samples) ?? []);
  const beats = samples.find((sample) => typeOf(sample) === POLAR_WORKOUTS_HEART_RATE_SAMPLES);
  if (beats) {
    workout = workoutSetHeartRate(
      workout,
      values(beats),
      whole(either(beats, "recording-rate", "recording_rate")) ?? 0,
    );
  }
  const strap = samples.some(
    (sample) =>
      typeOf(sample) === POLAR_WORKOUTS_RR_INTERVAL_SAMPLES && values(sample).some((value) => (value ?? 0) > 0),
  );
  return strap ? workoutSetHeartRateSource(workout, WORKOUT_CHEST) : workout;
}

/**
 * The instant an exercise starts at, in UTC; null without one. Polar gives the time on the clock of the athlete, and
 * apart how far this clock was from UTC; without that, the clock is that of `zone`. As WatchArchive.cs reads it.
 */
export function polarWorkoutsStart(exercise: JsonObject, zone: string): string | null {
  const written = /^(\d{4}-\d\d-\d\d)T(\d\d:\d\d)(?::(\d\d)(\.\d{1,3})?\d*)?$/.exec(
    jsonText(exercise.start_time) ?? "",
  );
  if (written === null) return null;
  const [, day = "", minute = "", second = "00", part = "0"] = written;
  const [performedOn, performedAt]: [Day, string] = [day, `${minute}:${second}`];
  const clock = Date.parse(`${performedOn}T${performedAt}Z`);
  // JavaScript takes the 31st of February for a day of March.
  if (Number.isNaN(clock) || new Date(clock).toISOString().slice(0, 10) !== performedOn) return null;
  const offset = jsonNumber(exercise.start_time_utc_offset);
  const start =
    offset !== null && Number.isInteger(offset) && Math.abs(offset) <= MAX_OFFSET_MINUTES
      ? clock - offset * 60_000
      : Date.parse(workoutMatchingStart({ performedOn, performedAt }, zone));
  return new Date(start + roundToEven(Number(part) * 1000)).toISOString();
}

const MAX_OFFSET_MINUTES = 14 * 60;

/** The type of the common model for the sport of Polar and its detail. */
export function polarWorkoutsSport(sport: string | null, detail: string | null): string {
  if (sport === null || !Object.hasOwn(SPORTS, sport)) return "other";
  const known = SPORTS[sport];
  if (known === undefined) return "other";
  return (detail !== null && Object.hasOwn(known.details, detail) ? known.details[detail] : undefined) ?? known.type;
}

/** The sports as Open Wearables 0.11.0 maps them: the type of a sport alone, and those of its details. */
const SPORTS: Readonly<Record<string, { readonly type: string; readonly details: Readonly<Record<string, string>> }>> =
  {
    RUNNING: {
      type: "running",
      details: {
        RUNNING_ROAD: "running",
        RUNNING_TRAIL: "trail_running",
        RUNNING_TREADMILL: "treadmill",
      },
    },
    CYCLING: {
      type: "cycling",
      details: {
        CYCLING_ROAD: "cycling",
        CYCLING_MOUNTAIN: "mountain_biking",
        CYCLING_INDOOR: "indoor_cycling",
        INDOOR_CYCLING: "indoor_cycling",
      },
    },
    OTHER: {
      type: "generic",
      details: {
        CYCLING_MOUNTAIN_BIKE: "mountain_biking",
        CYCLING_CYCLOCROSS: "cyclocross",
        AQUATICS_SWIMMING: "swimming",
        WALKING: "walking",
        WALKING_NORDIC: "walking",
        HIKING: "hiking",
        MOUNTAINEERING: "mountaineering",
        WINTERSPORTS_CROSS_COUNTRY_SKIING: "cross_country_skiing",
        WINTERSPORTS_ALPINE_SKIING: "alpine_skiing",
        WINTERSPORTS_BACKCOUNTRY_SKIING: "backcountry_skiing",
        WINTERSPORTS_DOWNHILL_SKIING: "alpine_skiing",
        WINTERSPORTS_SNOWBOARDING: "snowboarding",
        WINTERSPORTS_SNOWSHOEING: "snowshoeing",
        WINTERSPORTS_ICE_SKATING: "ice_skating",
        FITNESS_CARDIO: "cardio_training",
        JUMP_ROPE: "cardio_training",
        FITNESS_ELLIPTICAL: "elliptical",
        FITNESS_INDOOR_ROWING: "rowing_machine",
        FITNESS_STAIR_CLIMBING: "stair_climbing",
        WATERSPORTS_ROWING: "rowing",
        WATERSPORTS_KAYAKING: "kayaking",
        WATERSPORTS_CANOEING: "canoeing",
        WATERSPORTS_STAND_UP_PADDLING: "stand_up_paddleboarding",
        WATERSPORTS_SURFING: "surfing",
        WATERSPORTS_KITESURFING: "kitesurfing",
        WATERSPORTS_WINDSURFING: "windsurfing",
        WATERSPORTS_SAILING: "sailing",
        WATERSPORTS_WATERSKI: "water_skiing",
        TEAMSPORTS_SOCCER: "soccer",
        TEAMSPORTS_FOOTBALL: "football",
        TEAMSPORTS_AMERICAN_FOOTBALL: "american_football",
        TEAMSPORTS_BASEBALL: "baseball",
        TEAMSPORTS_BASKETBALL: "basketball",
        TEAMSPORTS_VOLLEYBALL: "volleyball",
        TEAMSPORTS_HANDBALL: "handball",
        TEAMSPORTS_RUGBY: "rugby",
        TEAMSPORTS_HOCKEY: "hockey",
        TEAMSPORTS_FLOORBALL: "floorball",
        RACKET_SPORTS_TENNIS: "tennis",
        RACKET_SPORTS_BADMINTON: "badminton",
        RACKET_SPORTS_SQUASH: "squash",
        RACKET_SPORTS_TABLE_TENNIS: "table_tennis",
        RACKET_SPORTS_PADEL: "padel",
        FITNESS_YOGA: "yoga",
        FITNESS_PILATES: "pilates",
        FITNESS_STRETCHING: "stretching",
        COMBAT_SPORTS_BOXING: "boxing",
        COMBAT_SPORTS_MARTIAL_ARTS: "martial_arts",
        KICKBOXING_MARTIAL_ARTS: "boxing",
        OUTDOOR_CLIMBING: "rock_climbing",
        INDOOR_CLIMBING: "indoor_climbing",
        ORIENTEERING: "orienteering",
        GOLF: "golf",
        INLINE_SKATING: "inline_skating",
        SKATEBOARDING: "skateboarding",
        HORSEBACK_RIDING: "horseback_riding",
        TRIATHLON: "triathlon",
        MOTORSPORTS: "motorcycling",
        DANCE: "dance",
      },
    },
    SWIMMING: {
      type: "swimming",
      details: {
        SWIMMING_POOL: "pool_swimming",
        SWIMMING_OPEN_WATER: "open_water_swimming",
      },
    },
    WALKING: {
      type: "walking",
      details: {},
    },
    STRENGTH_TRAINING: {
      type: "strength_training",
      details: {},
    },
    BASKETBALL: {
      type: "basketball",
      details: {},
    },
    SOCCER: {
      type: "soccer",
      details: {},
    },
    TENNIS: {
      type: "tennis",
      details: {},
    },
    MULTISPORT: {
      type: "multisport",
      details: {},
    },
  };

const objects = (items: readonly unknown[]) => items.map(jsonObject).filter((item) => item !== null);

/** AccessLink writes the names of zones and samples with hyphens; underscores are read too. */
const either = (row: JsonObject, name: string, other: string) => row[name] ?? row[other];

function typeOf(sample: JsonObject): string | null {
  const type = either(sample, "sample-type", "sample_type");
  return typeof type === "number" ? String(type) : jsonText(type);
}

/** A number as `double.Parse` reads it, with the spaces that it allows around. */
const NUMBER = /^[\t-\r ]*[+-]?(?:\d+\.?\d*|\.\d+)(?:[eE][+-]?\d+)?[\t-\r ]*$/;

/** The values of a sample, comma-separated; one that is not a number is null. */
const values = (sample: JsonObject): readonly (number | null)[] =>
  jsonText(sample.data)
    ?.split(",")
    .map((value) => (NUMBER.test(value) ? jsonNumber(Number(value)) : null))
    .map((value) => (value === null ? null : roundToEven(value))) ?? [];

const INT_MAX = 2_147_483_647;

function whole(value: unknown): number | null {
  const number = jsonNumber(value);
  return number !== null && Math.abs(number) < INT_MAX ? roundToEven(number) : null;
}

const DURATION =
  /^(-)?P(?:(\d+)Y)?(?:(\d+)M)?(?:(\d+)D)?(?:T(?=[\d.])(?:(\d+)H)?(?:(\d+)M)?(?:(\d+(?:\.\d*)?|\.\d*)S)?)?$/;

/** The whole seconds of an ISO 8601 duration ("PT52M"), a year being 365 days and a month 30; null when it is not one or
 * is negative. */
function seconds(value: unknown): number | null {
  const parts = DURATION.exec((jsonText(value) ?? "").trim());
  if (parts === null || parts.slice(2).every((part) => part === undefined)) return null;
  const [years = 0, months = 0, days = 0, hours = 0, minutes = 0, rest = 0] = parts
    .slice(2)
    .map((p) => Number(`0${p ?? ""}`));
  const allDays = (years + Math.trunc(months / 12)) * 365 + (months % 12) * 30 + days;
  const total = allDays * 86_400 + hours * 3600 + minutes * 60 + rest;
  if ((parts[1] !== undefined && total > 0) || total > INT_MAX) return null;
  return roundToEven(total);
}
