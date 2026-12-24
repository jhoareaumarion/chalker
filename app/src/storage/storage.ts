import { catalogues } from "../catalogues";
import { androidSqlite } from "./android";
import { Database } from "./database";
import { MigrationError, NewerDatabaseError, openFile, removeUnfinished } from "./open";
import { storageProblem } from "./problem";

let opened: Promise<Database> | undefined;

/** The data of the athlete: `const data = await database();`. There is none in a browser. */
export function database(): Promise<Database> {
  opened ??= open();
  return opened;
}

async function open(): Promise<Database> {
  try {
    await removeUnfinished(androidSqlite);
    const data = new Database(await openFile(androidSqlite));
    await data.addSeed(catalogues.movements, catalogues.aliases, new Date().toISOString());
    return data;
  } catch (error) {
    storageProblem.set(
      error instanceof NewerDatabaseError ? "newer" : error instanceof MigrationError ? "migration" : "other",
    );
    throw error;
  }
}

/** One row when something of the athlete's is there, without reading what it is. */
const anything = {
  read: (query: (sql: string, values: readonly never[]) => Promise<readonly unknown[]>) =>
    query(
      ["athletes", "sessions", "rep_max_records", "skill_achievements", "body_weights", "session_drafts"]
        .map((table) => `select 1 as found where exists (select 1 from ${table})`)
        .join(" union all "),
      [],
    ),
};

/**
 * Whether there is a logbook on this phone: begun, copied from the site or restored, it has its settings. One that was
 * used before the app had a first arrival may have none, and still holds sessions, records or skills.
 */
export async function hasLogbook(): Promise<boolean> {
  const data = await database();
  const has = (await data.all(anything)).length > 0;
  // An app stopped just after erasing everything (data/erase.ts) left what was deleted readable in the file.
  if (!has) await data.compact().catch(() => {});
  return has;
}
