import { catalogues } from "../../catalogues";
import { theLiftTrainings } from "../../data/lifting";
import { allMovements, allRecords, theAthlete } from "../../data/shared";
import type { Day } from "../../rules/days";
import { frenchDay, frenchNumber } from "../../rules/french";
import type { Beat } from "../../rules/pr-beat";
import { prRenfoFamilies } from "../../rules/pr-renfo";
import { prSessionFamilies } from "../../rules/pr-session";
import { retestCandidatesOf } from "../../rules/retest-candidates";
import type { Database } from "../../storage/database";
import { pickerTexts as texts } from "./liftWords";

// What the pickers of lifts read, and what their tiles say.

const movementList = async (data: Database) => [...(await allMovements(data)).values()];

export async function readPrChoices(data: Database, today: Day) {
  const [movements, records] = [await movementList(data), await allRecords(data)];
  // Of every day: a session done after today trains nothing yet.
  const trainings = (await theLiftTrainings(data)).filter((t) => t.on <= today);
  const candidates = retestCandidatesOf(trainings, records, movements, catalogues.movements, today);
  return prSessionFamilies(movements, records, catalogues.movements, candidates, today);
}

export const readRenfoChoices = async (data: Database, today: Day) =>
  prRenfoFamilies({
    catalogue: catalogues.movements,
    movements: await movementList(data),
    records: await allRecords(data),
    today,
    sex: (await theAthlete(data)).sex,
  });

const kg = (load: Beat["loadKg"]) => frenchNumber(load, "0.##");

/** What the tile of a PR session says of its lift. */
export function noteText({ reps, beat }: { reps: number; beat: Beat }) {
  if (beat.kind === "pr") {
    return texts(reps === 1 ? "Session.Tile.Pr" : "Session.Tile.PrReps", kg(beat.loadKg), String(reps));
  }
  return beat.kind === "estimate" ? texts("Session.Tile.Estimate", kg(beat.loadKg)) : texts("Session.Tile.None");
}

/** « À battre : 105 kg, le 14 nov. 2026 », or the estimate it comes from, or that the session starts from the bar. */
export function beatText({ kind, loadKg, date, estimate }: Beat, reps: number) {
  if (kind === "pr" && date) return texts("Session.Beat.Pr", kg(loadKg), frenchDay(date, "d MMM yyyy"));
  if (!estimate) return texts("Session.Beat.None");
  return estimate.fromAnotherLift
    ? texts("Session.Beat.Estimate", String(reps), kg(loadKg), estimate.from.name)
    : texts("Session.Beat.Estimate.Own", String(reps), kg(loadKg), String(estimate.fromReps));
}
