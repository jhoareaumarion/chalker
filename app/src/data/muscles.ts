import { catalogues } from "../catalogues";
import { addDays, type Day } from "../rules/days";
import { MOVEMENT_CATALOGUE_MUSCLES, movementCatalogueRatiosFor } from "../rules/movement-catalogue-rules";
import { type MuscleReview, muscleReviewLoad } from "../rules/muscle-review";
import { MUSCLE_VOLUME_DAYS } from "../rules/muscle-volume";
import type { SessionMap } from "../rules/session-map";
import type { Database } from "../storage/database";
import { sessions } from "../storage/tables";
import { allMovements, allRecords, shared } from "./shared";

/** What tells the muscles of a session. The warm-ups are marked, as on the site as it is configured. */
export const theSessionMap: (data: Database) => Promise<SessionMap> = shared(async (data) => ({
  catalogue: catalogues.movements,
  movements: await allMovements(data),
  records: await allRecords(data),
  withWarmups: true,
  ratiosFor: (lift, lifts) => movementCatalogueRatiosFor(catalogues.movements, lift, lifts),
}));

const done = "is_planned = 0";

/** The muscle review of a day: of the sessions, only those of its weeks and of the first day are read. */
export async function readMuscleReview(data: Database, today: Day): Promise<MuscleReview> {
  const [first] = await data.all(
    sessions,
    `${done} and performed_on = (select min(performed_on) from sessions where ${done})`,
  );
  const recent = await data.all(sessions, `${done} and performed_on >= ?`, addDays(today, 1 - MUSCLE_VOLUME_DAYS));
  return muscleReviewLoad(
    first?.performedOn ?? null,
    recent,
    await theSessionMap(data),
    today,
    MOVEMENT_CATALOGUE_MUSCLES,
  );
}
