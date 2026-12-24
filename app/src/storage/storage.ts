import { Capacitor } from "@capacitor/core";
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

/** Opens the data with the app, so that a problem is said at once. */
export function openStorage() {
  if (Capacitor.isNativePlatform()) database().catch(() => {}); // said by storageProblem
}
