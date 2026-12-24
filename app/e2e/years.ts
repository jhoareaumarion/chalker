import { cpSync, mkdirSync } from "node:fs";
import { join } from "node:path";
import { type Page, test } from "@playwright/test";
import { runnerImport } from "vite";
import type { Day } from "../src/rules/days";
import type * as Files from "../tests/data/file";
import { nodeSqlite } from "../tests/storage/node";
import { android, begun, type Play } from "./android";

const made = new Map<string, Promise<string>>();

/** The made-up years are written once per worker, and each test takes a copy. */
function original(today: Day, years: number): Promise<string> {
  const name = `years-${test.info().workerIndex}-${today}-${years}`;
  const known = made.get(name);
  if (known) return known;
  const folder = join(test.info().project.outputDir, name);
  const making = (async () => {
    mkdirSync(folder, { recursive: true });
    const { module } = await runnerImport<typeof Files>(join(import.meta.dirname, "../tests/data/file.ts"));
    await module.yearsIn(folder, today, years);
    return folder;
  })();
  made.set(name, making);
  return making;
}

/** A database that holds made-up years, of the test alone. */
export async function madeUpYears(today: Day = "2026-12-24", years = 3) {
  const folder = test.info().outputPath("data");
  cpSync(await original(today, years), folder, { recursive: true });
  return nodeSqlite(folder);
}

/**
 * The app on a phone that holds made-up years, on a day that never changes, at noon: before `page.goto`. `sqlite` reads
 * what the app wrote.
 */
export async function androidWithYears(
  page: Page,
  { today = "2026-12-24", years = 3, version }: { today?: Day; years?: number; version?: Play } = {},
) {
  const sqlite = await madeUpYears(today, years);
  if (years === 0) await begun(sqlite); // a new athlete who has been through the first arrival
  await page.clock.setFixedTime(`${today}T12:00:00+01:00`);
  return { ...(await android(page, version, sqlite)), sqlite };
}
