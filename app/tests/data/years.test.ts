import { describe, expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import type { Day } from "../../src/rules/days";
import type { PartText } from "../../src/rules/part-text";
import { sessionSummaryOf } from "../../src/rules/session-summary";
import { loadTrendCurrent } from "../../src/rules/trends";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { bodyWeights, nights, sessions, workouts } from "../../src/storage/tables";
import { partTexts, skillsetName } from "../../src/texts/texts";
import { everything } from "../storage/held";
import { newSqlite } from "../storage/node";
import { readLikeHome, workOutLikeHome } from "./like-home";
import { fillYears } from "./years";

const today = "2026-12-24";
/** For a slow machine: about a second is enough. */
const LIMIT = 60_000;

async function filled(years: number, today: Day) {
  const file = await openFile(await newSqlite());
  const data = new Database(file);
  await fillYears(data, { today, years });
  return { file, data };
}

async function shown(today: Day) {
  const { data } = await filled(3, today);
  const all = await data.all(sessions);
  expect(all.length).toBeGreaterThan(400);
  expect([...new Set(all.flatMap((s) => s.parts.map((p) => p.type)))].toSorted()).toEqual([
    "accessory",
    "amrap",
    "emom",
    "for_time",
    "free_form",
    "rest",
    "strength",
  ]);
  const planned = all.filter((s) => s.isPlanned).map((s) => s.performedOn);
  expect([planned.includes(today), planned.some((d) => d > today), planned.some((d) => d < today)]).toEqual([
    true,
    true,
    true,
  ]);
  expect((await data.all(nights)).at(-1)?.wakeDate).toBe(today);
  expect((await data.all(bodyWeights)).length).toBeGreaterThan(200);
  expect((await data.all(workouts)).filter((w) => w.sessionId !== null).length).toBeGreaterThan(100);

  const page = workOutLikeHome(await readLikeHome(data), today);
  expect(page.offers.length).toBeGreaterThan(0);
  expect(page.attempts.length).toBeGreaterThan(0);
  expect(page.forme?.reading).not.toBe(null);
  expect(page.forme && loadTrendCurrent(page.forme.load).load).not.toBe(null);
  expect(page.muscles.hasSessions).toBe(true);
  expect(page.skills.started.size).toBeGreaterThan(0);

  const words: PartText = {
    text: partTexts,
    skillsetName,
    warmupEnabled: true,
    skills: catalogues.skills,
    benchmarks: catalogues.benchmarks,
    movements: catalogues.movements,
  };
  const movements = await data.movements();
  for (const session of all) expect(sessionSummaryOf(session, movements, "d MMM", words)).not.toBe("");
}

describe("The made-up years", () => {
  it("are the same each time", { timeout: LIMIT }, async () => {
    const [one, other] = [await filled(1, today), await filled(1, today)];
    const rows = async ({ file }: typeof one) => (await everything(file)).rows;
    const without = (held: Record<string, unknown>) => JSON.stringify(held).replace(/"changed_at":"[^"]*"/g, "");
    expect(without(await rows(one))).toBe(without(await rows(other)));
  });

  // Another day of the week, and the days when the time changes.
  for (const day of [today, "2026-10-25", "2027-03-28"]) {
    it(`give every screen something to show on ${day}`, { timeout: LIMIT }, () => shown(day));
  }
});
