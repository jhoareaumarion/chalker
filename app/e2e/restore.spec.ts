import { readFileSync, statSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { expect, type Page, test } from "@playwright/test";
import { groupsOf, newRecoveryKey } from "../src/backup/recovery-key";
import { Database } from "../src/storage/database";
import { openFile } from "../src/storage/open";
import { sessions } from "../src/storage/tables";
import { sealed } from "../tests/backup/node-files";
import { nodeSqlite } from "../tests/storage/node";
import { android } from "./android";
import { madeUpYears } from "./years";

const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const button = (page: Page, name: string) => page.getByRole("button", { name, exact: true });

/** The made-up logbook, and a backup of it. */
async function backedUp() {
  const key = newRecoveryKey();
  const sqlite = await madeUpYears();
  const data = new Database(await openFile(sqlite));
  const folder = test.info().outputDir;
  await data.copyTo(join(folder, "copy"));
  const path = join(folder, "backup");
  writeFileSync(path, sealed(readFileSync(join(folder, "copy")), key));
  const file = { path, size: statSync(path).size, sha256: "" };
  const count = (await data.all(sessions)).length;
  await data.close();
  const newest = { id: "2", receivedAt: "2026-12-23T02:12:00Z", size: file.size };
  const stored = [newest, { ...newest, id: "1", receivedAt: "2026-12-22T02:05:00Z" }];
  return { sqlite, key, count, newest, stored, files: [file, file] };
}

test("a new phone gets the logbook back with the account and the key", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  const { key, count, stored, files } = await backedUp();
  const other = groupsOf(newRecoveryKey()).join(" ");
  const keyFile = `${groupsOf(key).join(" ")}\n`;
  const phone = await android(page, undefined, nodeSqlite(), { backups: { stored, files, keyFile } });
  await page.goto("/");
  await button(page, "Passer").click();
  await button(page, "Commencer").click();
  await page.getByRole("link", { name: "Restaurer une sauvegarde" }).click();
  await expect(title(page, "Restaurer une sauvegarde")).toBeFocused();
  await button(page, "Me connecter").click();
  await expect(title(page, "Choisis une sauvegarde")).toBeFocused();
  await page.getByRole("button", { name: "23 déc. 2026 à 03:12 La plus récente" }).click();

  await expect(title(page, "Ta clé de récupération")).toBeFocused();
  const field = page.getByLabel("Clé", { exact: true });
  await field.fill(other.slice(0, 24));
  await button(page, "Restaurer").click();
  await expect(field).toBeFocused();
  await expect(page.getByText("Il manque 4 caractères")).toBeVisible();
  expect(await phone.calls()).not.toContain("Backup.receive");
  await field.fill(other);
  await button(page, "Restaurer").click();
  await expect(page.getByRole("alert")).toContainText("Rien n’a été restauré");
  await expect(field).toHaveValue(other);

  await button(page, "Ouvrir le fichier de ma clé").click();
  await button(page, "Restaurer").click();
  await expect(title(page, "Ton carnet est restauré")).toBeFocused();
  await expect(page.locator("dl > div").first()).toHaveText(`Séances${count}`);
  await expect(page.getByText("Elles continuent, avec la même clé.")).toBeVisible();
  const calls = await phone.calls();
  expect(calls.filter((call) => call === "Backup.receive")).toHaveLength(1);
  // Android may take pictures again.
  expect(calls.lastIndexOf("Backup.hideKey")).toBeGreaterThan(calls.lastIndexOf("Backup.typeKey"));
  await button(page, "Aller à l’accueil").click();
  await expect(title(page, "Accueil")).toBeVisible();
});

test("from the page of the backups, it asks before it replaces the logbook", async ({ page }) => {
  const { sqlite, key, newest, stored, files } = await backedUp();
  const state = { on: true, ended: 0, late: false, failed: "other-phone" as const, last: newest };
  const phone = await android(page, undefined, sqlite, {
    name: "athlete@exemple.fr",
    backups: { state, key: newRecoveryKey(), stored, files },
  });
  await page.goto("/");
  await page.getByRole("link", { name: "Profil", exact: true }).click();
  await page.getByRole("link", { name: /Sauvegardes/ }).click();
  // Another phone took over: only its button sends from this one, and it asks first.
  await expect(button(page, "Sauvegarder maintenant")).toHaveCount(0);
  await button(page, "Sauvegarder ce téléphone").click();
  await expect(page.getByRole("dialog")).toContainText("L’autre téléphone ne sauvegardera plus le sien.");
  await button(page, "Annuler").click();
  expect(await phone.calls()).not.toContain("Backup.takeOver");

  await page.getByRole("link", { name: "Restaurer une sauvegarde" }).click();
  await page.getByRole("button", { name: "22 déc. 2026 à 03:05" }).click();
  // That of this phone does not open it.
  await expect(page.getByText("Elle a été faite avec une autre clé")).toBeVisible();
  await button(page, "Je n’ai plus ma clé").click();
  await page.getByRole("link", { name: "Retour" }).click();
  await page.getByLabel("Clé", { exact: true }).fill(key);
  await button(page, "Restaurer").click();
  const question = page.getByRole("dialog");
  await expect(question).toContainText("Remplacer le carnet de ce téléphone");
  await expect(question).toContainText("Toutes tes séances et tes saisies sont dans la sauvegarde.");
  await phone.back();
  await expect(question).toHaveCount(0);
  await expect(title(page, "Choisis une sauvegarde")).toBeVisible();
  await page.getByRole("button", { name: "22 déc. 2026 à 03:05" }).click();
  await page.getByLabel("Clé", { exact: true }).fill(key);
  await button(page, "Restaurer").click();
  await button(page, "Remplacer").click();
  await expect(title(page, "Ton carnet est restauré")).toBeFocused();
  await expect(page.getByText("Elles continuent, avec la clé de ce téléphone.")).toBeVisible();
});
