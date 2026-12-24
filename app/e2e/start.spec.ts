import { expect, type Page, test } from "@playwright/test";
import { Database } from "../src/storage/database";
import { openFile } from "../src/storage/open";
import type { Sqlite } from "../src/storage/sqlite";
import { achievements, athletes, records } from "../src/storage/tables";
import { nodeSqlite } from "../tests/storage/node";
import { android } from "./android";

// The first arrival, on a phone that holds nothing.

const main = (page: Page) => page.getByRole("main");
const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const button = (page: Page, name: string) => main(page).getByRole("button", { name, exact: true });
const tile = (page: Page, name: string) => page.getByRole("heading", { level: 2, name });
const count = (page: Page) => main(page).locator(".arr-top .num");

/** What the database holds of the athlete. */
async function held(sqlite: Sqlite) {
  const data = new Database(await openFile(sqlite));
  const all = {
    athletes: await data.all(athletes),
    skills: (await data.all(achievements)).length,
    records: (await data.all(records)).map((record) => String(record.loadKg)).sort(),
  };
  await data.close();
  return all;
}

test("a new athlete goes through the arrival, closing the app at each part of it", async ({ page }) => {
  await page.clock.setFixedTime("2026-12-24T12:00:00+01:00");
  await page.emulateMedia({ reducedMotion: "reduce" });
  const sqlite = nodeSqlite();
  const phone = await android(page, undefined, sqlite);
  await page.goto("/");

  await expect(title(page, "Première arrivée dans Chalker")).toBeFocused();
  await expect(page.getByRole("navigation")).toHaveCount(0);
  await expect(count(page)).toHaveText("1 / 4");
  expect(await phone.backIsOurs()).toBe(false); // back leaves the app
  await button(page, "Suivant").click();
  await expect(count(page)).toHaveText("2 / 4");
  await phone.back();
  await expect(count(page)).toHaveText("1 / 4");
  await expect(tile(page, "Note ta séance en salle")).toBeInViewport();
  // A swipe: the row scrolls by itself, and snaps to the next tile.
  await main(page)
    .getByRole("list", { name: "Présentation de Chalker, 4 tuiles" })
    .evaluate((row) => row.scrollBy(row.clientWidth, 0));
  await expect(count(page)).toHaveText("2 / 4");

  // « Passer » stops on where the data is, not past it.
  await button(page, "Passer").click();
  await expect(tile(page, "Tes données restent sur ton téléphone")).toBeInViewport();
  await expect(count(page)).toHaveText("4 / 4");
  await expect(button(page, "Passer")).toHaveCount(0);
  await expect(main(page).getByRole("list", { name: "Présentation de Chalker, 4 tuiles" })).toBeFocused();
  await page.reload();
  await expect(count(page)).toHaveText("4 / 4");
  await expect(tile(page, "Tes données restent sur ton téléphone")).toBeInViewport();

  await button(page, "Commencer").click();
  await expect(title(page, "Par où commencer ?")).toBeFocused();
  await button(page, "Commencer un nouveau carnet").click();
  await expect(title(page, "Ton point de départ")).toBeFocused();
  await button(page, "Continuer").click();
  await expect(main(page)).toContainText("Choisis Homme ou Femme pour continuer.");
  await expect(main(page).getByRole("radio", { name: "Homme" })).toBeFocused();
  await main(page).getByRole("radio", { name: "Femme" }).check({ force: true });
  await expect(main(page)).not.toContainText("Choisis Homme ou Femme");

  await button(page, "Tes skills Ajouter").click();
  await expect(title(page, "Tes skills")).toBeFocused();
  await main(page).getByText("Double-under", { exact: true }).click();
  await main(page).getByText("Rope climb", { exact: true }).click();
  await page.reload();
  await expect(main(page).getByRole("checkbox", { name: "Rope climb" })).toBeChecked();
  await button(page, "C’est bon").click();
  await expect(button(page, "Tes skills 2 choisis, 5 avec leurs étapes")).toBeVisible();

  await button(page, "Tes maxes Ajouter").click();
  await expect(title(page, "Tes maxes")).toBeFocused();
  const squat = main(page).getByRole("textbox", { name: "Back squat" });
  await squat.fill("abc");
  await button(page, "C’est bon").click();
  await expect(main(page)).toContainText("La charge doit être un nombre");
  await expect(squat).toBeFocused();
  await squat.fill("82,5");
  await page.reload();
  await expect(squat).toHaveValue("82,5");
  await phone.back();
  await expect(title(page, "Ton point de départ")).toBeFocused();
  await expect(main(page).getByRole("radio", { name: "Femme" })).toBeChecked();
  await expect(button(page, "Tes maxes 1 max")).toBeVisible();

  // Back, to the choice then the last tile, and forth again.
  await phone.back();
  await expect(title(page, "Par où commencer ?")).toBeFocused();
  await phone.back();
  await expect(count(page)).toHaveText("4 / 4");
  await button(page, "Commencer").click();
  await button(page, "Commencer un nouveau carnet").click();

  // Nothing is written before the end.
  await button(page, "Continuer").click();
  await expect(title(page, "Sauvegarder ton carnet ?")).toBeFocused();
  await page.reload();
  expect(await held(sqlite)).toEqual({ athletes: [], skills: 0, records: [] });
  await button(page, "Continuer sans sauvegarde").click();
  await expect(title(page, "Ton carnet est prêt")).toBeFocused();
  await expect(main(page)).toContainText("5 acquis");
  await expect(main(page)).toContainText("1 enregistré");
  const written = await held(sqlite);
  expect(written).toMatchObject({ athletes: [{ sex: "women" }], skills: 5, records: ["82.5"] });

  await button(page, "Noter une séance").click();
  await expect(page.getByRole("navigation", { name: "Navigation principale" })).toBeVisible();
  await expect(title(page, "Accueil")).toHaveCount(0);
  await phone.back();
  await expect(title(page, "Accueil")).toBeVisible();

  // Shown once.
  await page.reload();
  await expect(title(page, "Accueil")).toBeVisible();
});

for (const colorScheme of ["light", "dark"] as const) {
  test(`the arrival fits a small phone and a large text, ${colorScheme}`, async ({ page }, info) => {
    await page.emulateMedia({ colorScheme, reducedMotion: "reduce" });
    await android(page, undefined, nodeSqlite());
    await page.goto("/");
    const fits = async (screen: string) => {
      for (const [width, text] of [
        [320, "100%"],
        [360, "100%"],
        [320, "200%"],
      ] as const) {
        await page.setViewportSize({ width, height: 740 });
        await page.evaluate((size) => {
          document.documentElement.style.fontSize = size;
        }, text);
        const wide = await page.evaluate(() => document.documentElement.scrollWidth);
        expect(wide, `${screen} ${width} ${text}`).toBe(width);
        const path = info.outputPath(`${screen}-${width}-${parseInt(text, 10)}.png`);
        await page.screenshot({ path });
        // Its button is at the bottom of the screen, where no tabs are.
        const bar = await main(page).locator(".actionbar").boundingBox();
        expect(Math.round((bar?.y ?? 0) + (bar?.height ?? 0)), `${screen} ${width} ${text}`).toBe(740);
      }
      await page.setViewportSize({ width: 360, height: 740 });
      await page.evaluate(() => {
        document.documentElement.style.fontSize = "";
      });
    };
    await expect(title(page, "Première arrivée dans Chalker")).toBeAttached();
    await fits("tile-1");
    await button(page, "Suivant").click();
    await expect(count(page)).toHaveText("2 / 4");
    await fits("tile-2");
    await button(page, "Suivant").click();
    await expect(count(page)).toHaveText("3 / 4");
    await fits("tile-3");
    await button(page, "Suivant").click();
    await expect(count(page)).toHaveText("4 / 4");
    await fits("tile-4");
    await button(page, "Commencer").click();
    await fits("choice");
    await button(page, "Commencer un nouveau carnet").click();
    await button(page, "Continuer").click();
    await fits("level");
    await button(page, "Tes skills Ajouter").click();
    await main(page).getByText("Bar muscle-up", { exact: true }).click();
    await fits("skills");
    await button(page, "C’est bon").click();
    await button(page, "Tes maxes Ajouter").click();
    await main(page).getByRole("textbox", { name: "Snatch" }).fill("9999");
    await button(page, "C’est bon").click();
    await fits("maxes");
    await main(page).getByRole("textbox", { name: "Snatch" }).fill("");
    await button(page, "C’est bon").click();
    await main(page).getByRole("radio", { name: "Homme" }).check({ force: true });
    await button(page, "Continuer").click();
    await expect(title(page, "Sauvegarder ton carnet ?")).toBeVisible();
    await fits("backups");
    await button(page, "Activer les sauvegardes").click();
    await expect(title(page, "Ta clé de récupération")).toBeVisible();
    await fits("recovery-key");
    await button(page, "Continuer sans sauvegarde").click();
    await expect(title(page, "Ton carnet est prêt")).toBeVisible();
    await fits("ready");
  });
}
