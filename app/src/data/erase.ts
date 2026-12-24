import { catalogues } from "../catalogues";
import type { Database } from "../storage/database";
import { erasure } from "../storage/erase";
import { theSkillProgress } from "./skills";

/** What erasing everything takes away, counted (ResetCounts of Profile/Reset.cshtml.cs). */
export async function readErasure(data: Database) {
  return {
    sessions: await data.count("sessions"),
    records: await data.count("rep_max_records"),
    skills: (await theSkillProgress(data)).achieved.size,
    workouts: await data.count("workouts"),
    nights: await data.count("nights"),
    movements: await data.count("movements", "created_by_athlete_id is not null"),
    /** A session is half typed. */
    draft: (await data.count("session_drafts")) > 0,
  };
}

/**
 * Erases everything of the athlete's on the phone (#1112). Fails only when the data is all still there: what comes after
 * its transaction tidies up, and the app does it again when it can.
 */
export async function eraseEverything(
  data: Database,
  eraseCopies: () => Promise<void>,
  now = new Date().toISOString(),
): Promise<void> {
  await eraseCopies();
  await data.write(erasure);
  // Deleted already: without room to write the file again, what was deleted stays in its unused parts.
  await data.compact().catch(() => {});
  // A movement the athlete added may be one of the catalogue: back at once, and in any case when the app opens again.
  await data.addSeed(catalogues.movements, catalogues.aliases, now).catch(() => {});
}
