import { type MatchedSession, type MatchedWorkout, workoutMatchingProposals } from "../../src/rules/workout-matching";
import { compare } from "../comparison/compare";

interface Input {
  sessions: MatchedSession[];
  workouts: MatchedWorkout[];
  zone: string;
}

compare("workout-matchings", ({ sessions, workouts, zone }: Input) =>
  workoutMatchingProposals(sessions, workouts, zone),
);
