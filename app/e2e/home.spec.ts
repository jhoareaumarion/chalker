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

  // The tiles do not touch the title row above them.
  for (const name of ["Forme", "Progression"]) {
    const section = home.getByRole("region", { name, exact: true });
    const title = await section.locator(".title-row").boundingBox();
    const tiles = await section.locator(".kpi-grid").boundingBox();
    expect((tiles?.y ?? 0) - ((title?.y ?? 0) + (title?.height ?? 0))).toBeCloseTo(8, 0);
  }

  const muscles = home.getByRole("link", { name: /^Muscles/ });
  await muscles.scrollIntoViewIfNeeded();
  const at = await page.evaluate(() => scrollY);
  expect(at).toBeGreaterThan(0);
  await muscles.click();
  await expect(page.getByRole("heading", { level: 1, name: "Bilan musculaire" })).toBeVisible();
  await page.getByRole("main").getByRole("link", { name: "Retour à l'accueil" }).click();
  await expect(home.getByRole("heading", { level: 2, name: "Progression" })).toBeVisible();
  expect(await page.evaluate(() => scrollY)).toBe(at);
});
