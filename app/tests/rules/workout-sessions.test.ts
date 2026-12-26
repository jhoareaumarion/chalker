import { watchSpokenTime } from "../../src/rules/watch-texts";
import type { Workout } from "../../src/rules/workout";
import { workoutSessionOf } from "../../src/rules/workout-session";
import { workoutViewOf } from "../../src/rules/workout-view";
import runFr from "../../src/texts/runPage.fr.json";
import sessionsFr from "../../src/texts/sessions.fr.json";
import { reader, trainingTexts } from "../../src/texts/texts";
import { compare } from "../comparison/compare";

const text = reader(sessionsFr);
const sports: Record<string, string> = runFr;

compare("workout-sessions", ({ workout, zone }: { workout: Workout; zone: string }) => ({
  session: workoutSessionOf(
    workout,
    zone,
    sports[`Watch.Sport.${workout.sport}`] ?? "",
    (sport, kilometres) => text("Watch.Created", sport, `${kilometres} km`),
    "2026-12-16T09:00:00.000Z",
    () => "new",
  ),
  spoken: watchSpokenTime(trainingTexts, workoutViewOf(workout, zone).start),
}));
