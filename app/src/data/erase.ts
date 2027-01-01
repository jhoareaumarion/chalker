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

/** The data is erased, but the phone could not forget the account, or an app that is connected. Erasing again tries again. */
export class StillSignedInError extends Error {
  constructor(cause: unknown) {
    super("The data was erased, the sign-in was not", { cause });
  }
}

/** The data is erased, but the phone still has the recovery key of the backups. Erasing again tries again. */
export class KeyKeptError extends Error {
  constructor(cause: unknown) {
    super("The data was erased, the recovery key was not", { cause });
  }
}

/** Those that were made could not all be deleted from the homelab. Nothing else was erased. */
export class BackupsKeptError extends Error {
  constructor(cause: unknown) {
    super("The backups were not all deleted", { cause });
  }
}

/** What makes the backups (`backing` of src/backup/automatically.ts). */
export interface Backing {
  stop: (erase: boolean) => Promise<() => Promise<void>>;
  forget: () => Promise<void>;
}

export interface Erasing {
  /** The copies of the data that are on the phone. */
  eraseCopies: () => Promise<void>;
  backing: Backing;
  /** Those that the homelab has go too. */
  eraseBackups: boolean;
  /** The list of the reminders and what is shown of it (src/reminders). */
  forgetReminders: () => Promise<void>;
  /** The accesses to Polar and Withings (src/connections). */
  forgetConnections: () => Promise<void>;
  signOut: () => Promise<void>;
  /** The reports of a bug that wait or are typed, and the movements whose data is still to be asked for (src/reports). */
  forgetReports: () => void;
}

/** Nothing that the erasing takes away is there. */
async function isErased(data: Database): Promise<boolean> {
  for (const { table, where } of erasedRows) {
    if ((await data.count(table, where)) > 0) return false;
  }
  return true;
}

/**
 * Erases everything of the athlete's on the phone (#1112), then the recovery key and the reminders, then the accesses
 * to the brands and the sign-in to the homelab. An UnknownErasureError, a KeyKeptError and a StillSignedInError apart, it
 * fails only when the data is all still there, and the key and the sign-in too: so these come after. The backups stop
 * first, or one could leave meanwhile; `eraseBackups` deletes those that were made, which needs the sign-in. What comes
 * last tidies up, and the app does it again when it can.
 */
export async function eraseEverything(
  data: Database,
  { eraseCopies, backing, eraseBackups, forgetReminders, forgetConnections, signOut, forgetReports }: Erasing,
  now = new Date().toISOString(),
): Promise<void> {
  const again = await backing.stop(eraseBackups).catch((error: unknown) => {
    throw eraseBackups ? new BackupsKeptError(error) : error;
  });
  const goOn = async (error: unknown) => {
    await again().catch(() => {});
    throw error;
  };
  await eraseCopies().catch(goOn);
  await data.write(erasure).catch(async (error: unknown) => {
    // A write can fail once its commit went through (database.ts): only the database knows.
    const done = await isErased(data).catch(() => {
      throw new UnknownErasureError(error);
    });
    if (!done) await goOn(error);
  });
  forgetReports();
  const forgotten = await backing.forget().then(
    () => null,
    (error: unknown) => new KeyKeptError(error),
  );
  // Kept by the phone, outside the database. A failure is not said: the data is gone, and the plans of the list with it
  // at the next change or opening (src/reminders).
  await forgetReminders().catch(() => {});
  // One that fails does not keep the other.
  const kept = (await Promise.allSettled([forgetConnections(), signOut()])).find((one) => one.status === "rejected");
  // Deleted already: without room to write the file again, what was deleted stays in its unused parts.
  await data.compact().catch(() => {});
  // A movement the athlete added may be one of the catalogue: back at once, and in any case when the app opens again.
  await data.addSeed(catalogues.movements, catalogues.aliases, now).catch(() => {});
  if (kept) throw new StillSignedInError(kept.reason);
  if (forgotten) throw forgotten;
}
