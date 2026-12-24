import { expect, test } from "@playwright/test";
import { androidWithYears } from "./years";

test("Accueil shows the three sections of the years, and back finds it as it was left", async ({ page }) => {
  await androidWithYears(page);
  await page.goto("/");

  const home = page.getByRole("main");
  for (const name of ["À faire", "Forme", "Progression"]) {
    await expect(home.getByRole("heading", { level: 2, name, exact: true })).toBeVisible();
  }
  await expect(home.getByRole("link", { name: /^Charge des 7 derniers jours/ })).toBeAttached();
  await expect(home.getByRole("link", { name: /^Sommeil/ })).toBeAttached();

  await page.evaluate(() => scrollTo(0, 300));
  const at = await page.evaluate(() => scrollY);
  await home.getByRole("link", { name: /^Muscles/ }).click();
  await expect(page.getByRole("heading", { level: 1, name: "Bilan musculaire" })).toBeVisible();
  await page.evaluate(() => history.length);
  await page.getByRole("main").locator('a[href="#back"]').first().click();
  await expect(home.getByRole("heading", { level: 2, name: "Progression" })).toBeVisible();
  expect(await page.evaluate(() => scrollY)).toBe(at);
});
