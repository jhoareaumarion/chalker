import { existsSync } from "node:fs";
import { dirname, join } from "node:path";
import { expect, type Page, test } from "@playwright/test";
import { Database } from "../src/storage/database";
import { COPY, openFile } from "../src/storage/open";
import { type Sqlite, statement } from "../src/storage/sqlite";
import { androidWithYears } from "./years";

// Erasing everything from Profil, then the app opened again.

const dialog = (page: Page) => page.getByRole("dialog", { name: "Effacer tes données ?" });
const word = (page: Page) => dialog(page).getByLabel("Pour confirmer, tape EFFACER");
const erase = (page: Page) => dialog(page).getByRole("button", { name: "Tout effacer" });
const ask = (page: Page) => page.getByRole("button", { name: "Effacer mes données" }).click();
const arrival = (page: Page) => page.getByRole("heading", { level: 1, name: "Première arrivée dans Chalker" });

async function sessionsHeld(sqlite: Sqlite) {
  const data = new Database(await openFile(sqlite));
  const sessions = await data.count("sessions");
  await data.close();
  return sessions;
}

test("counts, asks for the word, erases, and finds nothing when opened again", async ({ page }) => {
  const phone = await androidWithYears(page, { years: 1 });
  const file = await openFile(phone.sqlite);
  const data = new Database(file);
  const sessions = await data.count("sessions");
  // The copy made before the migration to a later version of the app.
  const copy = join(dirname(file.path), `${COPY}.db`);
  await data.copyTo(copy);
  await data.close();
  await page.goto("/");
  await page.getByRole("navigation").getByRole("link", { name: "Profil" }).click();

  await ask(page);
  await expect(dialog(page).getByRole("button", { name: "Annuler" })).toBeFocused();
  await expect(dialog(page).getByRole("listitem").first()).toHaveText(`${sessions} séances`);
  await expect(erase(page)).toBeDisabled();
  await word(page).fill("efface");
  await expect(erase(page)).toBeDisabled();
  await word(page).fill("  effacer ");
  await expect(erase(page)).toBeEnabled();

  // Back, as « Annuler », erases nothing, and the word is typed again.
  await phone.back();
  await expect(dialog(page)).toHaveCount(0);
  await ask(page);
  await expect(word(page)).toHaveValue("");

  await word(page).fill("EFFACER");
  await erase(page).click();
  await expect(arrival(page)).toBeFocused();
  await expect(page.getByRole("status")).toHaveText("Tes données ont été effacées.");
  await expect(page.getByRole("navigation")).toHaveCount(0);
  expect(await phone.calls()).toContain("remove");

  await page.reload();
  await expect(arrival(page)).toBeVisible();
  await expect(page.getByRole("status")).toHaveCount(0);
  expect(existsSync(copy)).toBe(false);
  expect(await sessionsHeld(phone.sqlite)).toBe(0);
});

test("says that nothing was erased when the database refuses", async ({ page }) => {
  const phone = await androidWithYears(page, { years: 1 });
  const file = await openFile(phone.sqlite);
  await file.run([
    statement("create trigger refuse before delete on athletes begin select raise(abort, 'no room'); end"),
  ]);
  await file.close();
  const sessions = await sessionsHeld(phone.sqlite);
  await page.goto("/");
  await page.getByRole("navigation").getByRole("link", { name: "Profil" }).click();

  await ask(page);
  await word(page).fill("EFFACER");
  await erase(page).click();

  await expect(dialog(page).getByRole("alert")).toContainText("Rien n'a été effacé.");
  await expect(word(page)).toHaveValue("");
  await expect(erase(page)).toBeDisabled();
  expect(await sessionsHeld(phone.sqlite)).toBe(sessions);
});
