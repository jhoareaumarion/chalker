import { catalogues } from "../catalogues";
import type { Database } from "../storage/database";
import { erasedRows, erasure } from "../storage/erase";
import { draftKinds } from "./sessionDrafts";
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
    /** A session is half typed, or half done. */
    drafts: await draftKinds(data),
  };
}

/** The erasing failed, and the database cannot say whether it was done. */
export class UnknownErasureError extends Error {
  constructor(cause: unknown) {
    super("Whether the data was erased is not known", { cause });
  }
}

/** The data is erased, but the phone could not forget the account. Erasing again tries again. */
export class StillSignedInError extends Error {
  constructor(cause: unknown) {
    super("The data was erased, the sign-in was not", { cause });
  }
}

/** Nothing that the erasing takes away is there. */
async function isErased(data: Database): Promise<boolean> {
  for (const { table, where } of erasedRows) {
    if ((await data.count(table, where)) > 0) return false;
  }
  return true;
}

/**
 * Erases everything of the athlete's on the phone (#1112), its reminders included, then signs it out of the homelab. An UnknownErasureError and a
 * StillSignedInError apart, it fails only when the data is all still there, and the sign-in too: so the sign-out comes
 * after. What comes last tidies up, and the app does it again when it can.
 */
export async function eraseEverything(
  data: Database,
  eraseCopies: () => Promise<void>,
  signOut: () => Promise<void>,
  forgetReminders: () => Promise<void>,
  now = new Date().toISOString(),
): Promise<void> {
  await eraseCopies();
  await data.write(erasure).catch(async (error: unknown) => {
    // A write can fail once its commit went through (database.ts): only the database knows.
    const done = await isErased(data).catch(() => {
      throw new UnknownErasureError(error);
    });
    if (!done) throw error;
  });
  // Kept by the phone, outside the database. A failure is not said: the data is gone, and the plans of the list with it
  // at the next change or opening (src/reminders).
  await forgetReminders().catch(() => {});
  const signedOut = await signOut().then(
    () => null,
    (error: unknown) => new StillSignedInError(error),
  );
  // Deleted already: without room to write the file again, what was deleted stays in its unused parts.
  await data.compact().catch(() => {});
  // A movement the athlete added may be one of the catalogue: back at once, and in any case when the app opens again.
  await data.addSeed(catalogues.movements, catalogues.aliases, now).catch(() => {});
  if (signedOut) throw signedOut;
}
