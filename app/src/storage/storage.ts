import { catalogues } from "../catalogues";
import { androidSqlite } from "./android";
import { Database } from "./database";
import { MigrationError, NewerDatabaseError, openFile, removeUnfinished } from "./open";
import { storageProblem } from "./problem";
import { athletes } from "./tables";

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

/** Whether there is a logbook on this phone: begun, copied from the site or restored, it has its settings. */
export async function hasLogbook(): Promise<boolean> {
  return (await (await database()).all(athletes)).length > 0;
}
