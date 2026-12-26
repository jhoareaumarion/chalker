import { localTime } from "./local-time";
import type { Session } from "./session";
import { sessionCreate } from "./session-rules";
import { type Workout, workoutIsCardio } from "./workout";
import { workoutViewOf } from "./workout-view";

// Workouts.cshtml.cs, « Créer une séance »: a done session made from a cardio workout.

/**
 * A done session at the start of the workout, on the clock of the athlete, with one Free-form part naming the sport and
 * the distance. Null for a sport without a pace. The workout is not linked yet. `describe` writes « Course, 5,8 km ».
 */
export function workoutSessionOf(
  workout: Pick<Workout, "sport" | "startsAt" | "endsAt" | "durationSeconds" | "distanceMeters">,
  zone: string,
  sport: string,
  describe: (sport: string, kilometres: string) => string,
  now: string,
  newId: () => string,
): Session | null {
  if (!workoutIsCardio(workout)) return null;
  const { distance } = workoutViewOf(workout, zone);
  const { day, time } = localTime(new Date(workout.startsAt), zone);
  return sessionCreate(
    {
      performedOn: day,
      performedAt: `${time.slice(0, 5)}:00`,
      notes: null,
      parts: [
        {
          type: "free_form",
          id: "",
          position: 0,
          description: distance === null ? sport : describe(sport, distance),
          sourceKind: "manual",
          times: 1,
          blockRounds: null,
          isWarmup: false,
          sourceText: null,
          benchmarkKey: null,
          benchmarkVersion: null,
          movements: [],
        },
      ],
      planned: false,
      rpe: null,
    },
    now,
    newId,
  );
}
