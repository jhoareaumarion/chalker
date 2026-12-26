import { expect, test } from "@playwright/test";
import { allMovements } from "../src/data/shared";
import { Decimal } from "../src/rules/decimal";
import type { Session, StrengthSet } from "../src/rules/session";
import { Database, save } from "../src/storage/database";
import { newId } from "../src/storage/ids";
import { openFile } from "../src/storage/open";
import type { Sqlite } from "../src/storage/sqlite";
import { sessionDrafts, sessions } from "../src/storage/tables";
import { androidWithYears } from "./years";

/** A Force part, a Renfo with a hold and a rest, and an AMRAP, planned for the day. */
async function planned(sqlite: Sqlite): Promise<Session> {
  const data = new Database(await openFile(sqlite));
  const byName = new Map([...(await allMovements(data)).values()].map(({ name, id }) => [name, id]));
  const id = (name: string) => byName.get(name) ?? "";
  const part = {
    position: 0,
    description: null,
    sourceKind: "manual",
    times: 1,
    blockRounds: null,
    isWarmup: false,
    sourceText: null,
    benchmarkKey: null,
    benchmarkVersion: null,
    movements: [],
  } as const;
  const set = (position: number, reps: number, load: string, isWarmup = false): StrengthSet => ({
    id: newId(),
    position,
    isWarmup,
    movementId: id("Back squat"),
    reps,
    loadKg: Decimal.of(load),
    prDeclined: false,
    failed: false,
    repsInReserve: null,
    prescribedPercent: null,
  });
  const line = (position: number, name: string, reps: number | null, unit?: "kg" | "second", value = 0) => ({
    id: newId(),
    position,
    setPosition: 0,
    movementId: id(name),
    isWarmup: false,
    isBuyIn: false,
    intervalSeconds: null,
    block: 0,
    reps,
    prDeclined: false,
    restSeconds: name === "Rest" ? 90 : null,
    quantities: unit ? [{ id: newId(), unit, value: Decimal.of(value), pair: false }] : [],
  });
  const plan: Session = {
    id: newId(),
    performedOn: "2026-12-24",
    performedAt: "18:30:00",
    notes: null,
    rpe: null,
    durationSeconds: null,
    durationSource: null,
    createdAt: "2026-12-20T09:00:00.000Z",
    updatedAt: "2026-12-20T09:00:00.000Z",
    isPlanned: true,
    plannedSkills: [],
    areaKey: null,
    plannedLifts: [],
    remindedBeforeAt: null,
    remindedAfterAt: null,
    plannedSets: [],
    parts: [
      {
        ...part,
        id: newId(),
        type: "strength",
        firstPrSearch: false,
        capSeconds: 1200,
        note: null,
        sets: [set(0, 5, "60", true), set(1, 3, "102.5"), set(2, 3, "105")],
      },
      {
        ...part,
        id: newId(),
        position: 1,
        type: "accessory",
        times: 3,
        movements: [
          line(0, "Pendlay row", 12, "kg", 50),
          line(1, "Box pike push-up", 10),
          line(2, "Plank", null, "second", 30),
          line(3, "Rest", null),
        ],
      },
      {
        ...part,
        id: newId(),
        position: 2,
        type: "amrap",
        durationSeconds: 840,
        rounds: null,
        extraReps: null,
        lastRoundReps: null,
        movements: [line(0, "Wall ball", 15, "kg", 9), line(1, "Burpee", 10), line(2, "Kipping handstand push-up", 5)],
      },
    ],
  };
  await data.write(save(sessions, plan));
  await data.close();
  return plan;
}

// What a browser alone shows: the page is lost in a rest and opens on it again from the database, and nothing is wider than
// a small phone, at a large text too. The rest of a run is in tests/screens/run.test.tsx.
test("a run whose page is lost opens again on its rest, and fits a phone of 320 px", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 740 });
  const { sqlite, calls, notificationsAre } = await androidWithYears(page);
  await planned(sqlite);
  const start = Date.parse("2026-12-24T12:00:00+01:00");
  const at = (seconds: number) => page.clock.setFixedTime(start + seconds * 1000);
  const fits = async () => {
    for (const size of ["200%", "100%"]) {
      await page.evaluate((text) => {
        document.documentElement.style.fontSize = text;
      }, size);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
    }
  };
  await page.goto("/");
  await notificationsAre({ allowed: false, toAsk: true });
  const main = page.getByRole("main");
  await main
    .getByRole("link", { name: /^Faire la séance/ })
    .first()
    .click();
  await expect(main.getByRole("heading", { level: 1, name: "Ton ressenti" })).toBeVisible();
  await fits();
  await main
    .getByRole("group", { name: /Ta fatigue/ })
    .getByRole("radio", { name: "10", exact: true })
    .check();
  await main
    .getByRole("group", { name: /Tes courbatures/ })
    .getByRole("radio", { name: "6", exact: true })
    .check();
  await fits();
  await main.getByRole("button", { name: "Continuer" }).click();
  await expect(main.getByRole("heading", { level: 1, name: "Ta séance" })).toBeVisible();
  await expect(main.getByText("Fatigue 10/10 · Courbatures 6/6")).toBeVisible();
  await fits();
  // A second later: a tap right after the screen before is the same finger.
  await at(1);
  await main.getByRole("button", { name: "Commencer" }).click();
  await expect(main.getByRole("heading", { level: 1, name: "Suis ta séance sans rouvrir Chalker" })).toBeVisible();
  await fits();
  await main.getByRole("button", { name: "Continuer sans notification" }).click();
  await expect(main.getByText("Back squat", { exact: true })).toBeVisible();
  await fits();
  await at(10);
  await main.getByRole("button", { name: "Série terminée" }).click();
  await expect(main.getByRole("timer")).toHaveText("4:00");
  expect(await calls()).toContain("keepOn");
  // The screen does not wait for the set to be written: a reload at once could cut the write off.
  const data = new Database(await openFile(sqlite));
  const keptStep = async () =>
    JSON.parse((await data.all(sessionDrafts))[0]?.content ?? "null")?.progress.parts[0].step;
  await expect.poll(keptStep).toBe(1);
  await data.close();

  await at(70);
  await page.reload();
  await expect(main.getByRole("timer")).toHaveText("3:00");
  await expect(main.getByText("Ton repos a continué.")).toBeVisible();
  await fits();

  await main.getByRole("button", { name: "AMRAP C" }).click();
  await main.getByRole("button", { name: "Lancer le chrono" }).click();
  await at(73 + 288);
  await expect(main.getByRole("timer")).toHaveText("9:12");
  await fits();
  await at(74 + 288);
  await main.getByRole("button", { name: "Terminé", exact: true }).click();
  await expect(main.getByRole("heading", { level: 1, name: "Ton score" })).toBeVisible();
  await main.getByRole("button", { name: "Continuer" }).click();
  await expect(main.getByRole("alert")).toBeFocused();
  await fits();
});
