import { expect, type Page, test } from "@playwright/test";
import { nodeSqlite } from "../tests/storage/node";
import { android } from "./android";

const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const button = (page: Page, name: string) => page.getByRole("button", { name, exact: true });

test("a new logbook begins with its backups, once the key was kept and checked", async ({ page }) => {
  await page.emulateMedia({ reducedMotion: "reduce" });
  const phone = await android(page, undefined, nodeSqlite());
  await page.goto("/");
  await button(page, "Passer").click();
  await button(page, "Commencer").click();
  await button(page, "Commencer un nouveau carnet").click();
  await page.getByRole("radio", { name: "Femme" }).check({ force: true });
  await button(page, "Continuer").click();
  await expect(title(page, "Sauvegarder ton carnet ?")).toBeFocused();
  await button(page, "Activer les sauvegardes").click(); // signs in first
  await expect(title(page, "Ta clé de récupération")).toBeFocused();
  const groups = (await page.locator(".recovery-key span").allTextContents()).map((group) => group.trim());
  expect(groups).toHaveLength(6);

  await button(page, "Continuer").click();
  await expect(page.getByText("Garde ta clé, puis coche la case.")).toBeVisible();
  await page.getByLabel("Ma clé est en lieu sûr").check();
  await button(page, "Continuer").click();
  await expect(title(page, "Vérifie ta clé")).toBeFocused();
  await expect(page.locator(".recovery-key")).toHaveCount(0);

  const fields = page.getByRole("textbox");
  await expect(fields).toHaveCount(2);
  await fields.first().fill("0000");
  await button(page, "Terminer").click();
  await expect(fields.first()).toBeFocused();
  await expect(fields.first()).toHaveAttribute("aria-invalid", "true");
  // Back to the key, which is the same.
  await phone.back();
  await expect(page.locator(".recovery-key")).toHaveText(`${groups.join(" ")} `);
  await button(page, "Continuer").click();
  for (const field of await fields.all()) {
    const label = await page.locator(`label[for="${await field.getAttribute("id")}"]`).textContent();
    await field.fill((groups[Number(label?.at(-1)) - 1] ?? "").toLowerCase());
  }
  expect(await phone.calls()).not.toContain("Backup.turnOn");
  await button(page, "Terminer").click();
  await expect(title(page, "Ton carnet est prêt")).toBeFocused();
  await expect(page.getByText("Activées. La première se fait maintenant.")).toBeVisible();
  // Android may take pictures again.
  const calls = await phone.calls();
  expect(calls.lastIndexOf("Backup.hideKey")).toBeGreaterThan(calls.indexOf("Backup.turnOn"));
  await button(page, "Aller à l’accueil").click();
  await expect(title(page, "Accueil")).toBeVisible();
});

test("the page of the backups makes one, says when none was made, and turns them off", async ({ page }) => {
  const last = { id: "1", receivedAt: "2026-12-14T02:07:00Z", size: 4_000_000 };
  const state = { on: true, ended: 0, late: true, last };
  await android(page, undefined, undefined, {
    name: "athlete@exemple.fr",
    backups: { state, stored: [last], fails: "offline" },
  });
  await page.goto("/");
  await expect(page.getByText("Aucune sauvegarde depuis le 14 déc. 2026")).toBeVisible();
  await button(page, "Sauvegarder maintenant").click();
  await expect(title(page, "Sauvegardes")).toBeVisible();
  await expect(page.getByRole("alert")).toContainText("Pas de réseau. Celle du 14 déc. 2026 à 03:07 est toujours là.");
  await expect(page.getByText("Sauvegarde faite")).toHaveCount(0);

  await button(page, "Désactiver les sauvegardes").click();
  await page.getByLabel("Effacer aussi celle déjà faite").check();
  await button(page, "Désactiver").click();
  await expect(title(page, "Accueil")).toBeVisible();
  await expect(page.getByText("Aucune sauvegarde depuis")).toHaveCount(0);
});
