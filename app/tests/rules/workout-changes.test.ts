import {
  type Workout,
  workoutDismiss,
  workoutLink,
  workoutRedraw,
  workoutTakeZones,
  workoutUnlink,
} from "../../src/rules/workout";
import { compare } from "../comparison/compare";

interface Input {
  workout: Workout;
  sessionId: string;
  drawn: Workout;
}

compare("workout-changes", ({ workout, sessionId, drawn }: Input) => ({
  linked: workoutLink(workout, sessionId),
  unlinked: workoutUnlink(workout),
  dismissed: workoutDismiss(workout, sessionId),
  zones: workoutTakeZones(workout, drawn),
  redrawn: workoutRedraw(workout, drawn),
}));
