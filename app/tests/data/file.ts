import type { Day } from "../../src/rules/days";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { nodeSqlite } from "../storage/node";
import { fillYears } from "./years";

/**
 * The made-up years as the database of the app, in a folder that exists; `nodeSqlite(folder)` opens it. Outside Vite, in
 * a browser test or in vite.config.ts, `runnerImport` loads this file.
 */
export async function yearsIn(folder: string, today: Day, years: number): Promise<void> {
  const data = new Database(await openFile(nodeSqlite(folder)));
  if (years > 0) await fillYears(data, { today, years });
  await data.close();
}
