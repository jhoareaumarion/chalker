import { expect, type Page, test } from "@playwright/test";
import { androidWithYears } from "./years";

const main = (page: Page) => page.getByRole("main");
const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });

test("a weight is added from Profil, on the wheel, and back returns to Profil with it", async ({ page }) => {
  await androidWithYears(page);
  await page.goto("/");
  await page.getByRole("navigation").getByRole("link", { name: "Profil" }).click();

  await main(page)
    .getByRole("link", { name: /^Poids/ })
    .click();
  await expect(title(page, "Poids")).toBeFocused();
  await main(page).getByRole("link", { name: "Ajouter un poids" }).click();

  const wheel = main(page).getByRole("spinbutton", { name: "Poids : kilos" });
  await wheel.press("Home");
  await expect(wheel).toHaveAttribute("aria-valuetext", "20,0 kilos");
  await wheel.press("PageUp");
  await expect(wheel).toHaveAttribute("aria-valuetext", "20,5 kilos");
  await main(page).getByRole("button", { name: "Enregistrer" }).click();

  await expect(main(page).getByRole("status")).toContainText("20,5");
  await main(page).getByRole("link", { name: "Retour au profil" }).click();
  await expect(main(page).getByRole("link", { name: /^Poids/ })).toContainText("20,5 kg · 24 déc. 2026");
});

test("the sessions tile of Accueil opens the target, and saving it leads to Profil", async ({ page }) => {
  await androidWithYears(page);
  await page.goto("/");

  await main(page).locator('a[href="#/profile/target"]').click();
  await expect(title(page, "Objectif de la semaine")).toBeFocused();
  await main(page).getByRole("radio", { name: "4", exact: true }).check();
  await main(page).getByRole("button", { name: "Enregistrer" }).click();

  await expect(title(page, "Profil")).toBeFocused();
  await expect(main(page).getByRole("status")).toContainText("Objectif enregistré.");
  await expect(main(page).getByRole("link", { name: /^Objectif de la semaine/ })).toContainText("4 / semaine");
});

test("each page of the settings opens on its title", async ({ page }) => {
  await androidWithYears(page);
  await page.goto("/");
  await page.getByRole("navigation").getByRole("link", { name: "Profil" }).click();

  for (const [row, name] of [
    [/^Séance/, "Séance"],
    [/^Standards/, "Standards par défaut"],
    [/^Taille/, "Taille"],
  ] as const) {
    await main(page).getByRole("link", { name: row }).click();
    await expect(title(page, name)).toBeFocused();
    await main(page).getByRole("link", { name: "Retour au profil" }).click();
    await expect(title(page, "Profil")).toBeVisible();
  }
});
