import { workoutPaceOf } from "../../src/rules/workout-pace";
import { compare } from "../comparison/compare";

interface Input {
  sport: string;
  distanceMeters: number | null;
  durationSeconds: number;
}

compare("workout-paces", ({ sport, distanceMeters, durationSeconds }: Input) =>
  workoutPaceOf(sport, distanceMeters, durationSeconds),
);
