import { readFileSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { expect, type Page, test } from "@playwright/test";
import { groupsOf, newRecoveryKey } from "../src/backup/recovery-key";
import { Database } from "../src/storage/database";
import { openFile } from "../src/storage/open";
import { sessions } from "../src/storage/tables";
import { sealed } from "../tests/backup/node-files";
import { nodeSqlite } from "../tests/storage/node";
import { android } from "./android";
import { androidWithYears, madeUpYears } from "./years";

const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const button = (page: Page, name: string) => page.getByRole("button", { name, exact: true });

test("from Profil, a new key is checked before the protected file, and the readable one is asked", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  const phone = await androidWithYears(page, { years: 1 });
  await page.goto("/");
  await page.getByRole("link", { name: "Profil", exact: true }).click();
  await page.getByRole("link", { name: /Copie dans un fichier/ }).click();
  await expect(title(page, "Copie dans un fichier")).toBeFocused();

  await page.getByRole("button", { name: /^Fichier protégé/ }).click();
  await expect(title(page, "Ta clé de récupération")).toBeFocused();
  const key = (await page.locator(".recovery-key").innerText()).trim().split(/\s+/);
  await page.getByText("Ma clé est en lieu sûr").click();
  await button(page, "Continuer").click();
  await expect(title(page, "Vérifie ta clé")).toBeFocused();
  for (const field of await page.getByLabel(/^Groupe \d$/).all()) {
    const at = Number((await field.evaluate((input: HTMLInputElement) => input.labels?.[0]?.textContent))?.at(-1));
    await field.fill(key[at - 1] ?? "");
  }
  await button(page, "Terminer").click();
  await expect(page.getByRole("status").filter({ hasText: "Fichier enregistré" })).toContainText(
    "chalker-2026-12-24.sauvegarde. Il s’ouvre avec ta clé de récupération.",
  );
  // The backups stay off.
  expect(await phone.calls()).not.toContain("Backup.turnOn");

  // The key that made a file is not asked again.
  await page.getByRole("button", { name: /^Fichier protégé/ }).click();
  await expect(page.getByRole("status").filter({ hasText: "Fichier enregistré" })).toBeVisible();
  await expect(title(page, "Copie dans un fichier")).toBeVisible();

  await page.getByRole("button", { name: /^Fichier lisible/ }).click();
  await expect(page.getByRole("dialog")).toContainText("Ce fichier n’est pas protégé");
  await button(page, "Annuler").click();
  await page.getByRole("button", { name: /^Fichier lisible/ }).click();
  await button(page, "Enregistrer quand même").click();
  await expect(page.getByRole("status").filter({ hasText: "Fichier enregistré" })).toContainText(
    "chalker-2026-12-24.json. Toute personne qui l’a peut le lire.",
  );
  const saved = await phone.saved();
  expect(JSON.parse(saved.text).sessions.length).toBeGreaterThan(0);
});

test("a new phone gets the logbook back from a file with the key alone", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  const key = newRecoveryKey();
  const sqlite = await madeUpYears("2026-12-24", 1);
  const data = new Database(await openFile(sqlite));
  const copy = join(test.info().outputDir, "copy");
  await data.copyTo(copy);
  const path = join(test.info().outputDir, "file.sauvegarde");
  writeFileSync(path, sealed(readFileSync(copy), key));
  const count = (await data.all(sessions)).length;
  await data.close();

  const phone = await android(page, undefined, nodeSqlite(), { files: { chooses: ["not-a-backup", { path }] } });
  await page.goto("/");
  await button(page, "Passer").click();
  await button(page, "Commencer").click();
  await page.getByRole("link", { name: "Restaurer une sauvegarde" }).click();
  await page.getByRole("button", { name: /^Restaurer depuis un fichier/ }).click();
  await expect(page.getByRole("alert")).toContainText("Ce fichier n’est pas une sauvegarde");
  await page.getByRole("button", { name: /^Restaurer depuis un fichier/ }).click();
  await expect(title(page, "Ta clé de récupération")).toBeFocused();
  await page.getByLabel("Clé", { exact: true }).fill(groupsOf(key).join(" "));
  await button(page, "Restaurer").click();
  await expect(title(page, "Ton carnet est restauré")).toBeFocused();
  await expect(page.locator("dl > div").first()).toHaveText(`Séances${count}`);
  // No account was needed, and the backups are not touched.
  const calls = await phone.calls();
  expect(calls).not.toContain("Account.signIn");
  expect(calls).not.toContain("Backup.restoring");
  await button(page, "Aller à l’accueil").click();
  await expect(title(page, "Accueil")).toBeVisible();
});
