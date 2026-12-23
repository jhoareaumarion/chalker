import {
  type Workout,
  type WorkoutZone,
  workoutCardioDose,
  workoutIsCardio,
  workoutPace,
  workoutReceive,
  workoutSetDevice,
  workoutSetHeartRate,
  workoutSetHeartRateSource,
  workoutSetZones,
  workoutShowsMaximum,
  workoutSourceFor,
} from "../../src/rules/workout";
import { compare } from "../comparison/compare";

interface Input {
  given: Omit<Workout, "id" | "endsAt">;
  zones: WorkoutZone[] | null;
  samples: (number | null)[] | null;
  rate: number;
  source: string | null;
  device: string | null;
}

compare("workouts", ({ given: g, zones, samples, rate, source, device }: Input) => {
  let workout = workoutReceive(
    g.provider,
    g.sourceId,
    g.sport,
    g.startsAt,
    g.durationSeconds,
    g.averageHeartRate,
    g.maximumHeartRate,
    g.distanceMeters,
    () => "new",
  );
  if (zones) workout = workoutSetZones(workout, zones);
  if (samples) workout = workoutSetHeartRate(workout, samples, rate);
  workout = workoutSetDevice(workoutSetHeartRateSource(workout, source), device);
  return {
    workout,
    isCardio: workoutIsCardio(workout),
    pace: workoutPace(workout),
    dose: workoutCardioDose(workout),
    sources: [null, "chest", "wrist", "elbow"].flatMap((choice) => [
      workoutSourceFor(workout, choice, false),
      workoutSourceFor(workout, choice, true),
    ]),
    showsMaximum: workoutShowsMaximum(workout.heartRateSource),
  };
});
