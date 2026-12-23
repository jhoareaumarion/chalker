import type { Day } from "../../src/rules/days";
import { workoutMatchingStart } from "../../src/rules/workout-matching";
import { compare } from "../comparison/compare";

compare("workout-starts", ({ zone, ...session }: { performedOn: Day; performedAt: string; zone: string }) =>
  workoutMatchingStart(session, zone),
);
