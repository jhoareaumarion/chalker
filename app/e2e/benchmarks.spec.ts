import { expect, type Page, test } from "@playwright/test";
import { androidWithYears } from "./years";

// What needs a real layout: the smallest width, and the list left where it was. The content of the pages and what they
// save is tested without a browser (tests/screens/benchmarks.test.tsx).

const main = (page: Page) => page.getByRole("main");
const fits = async (page: Page) =>
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(320);

test("the benchmarks fit the smallest phone, and back finds the list where it was", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 640 });
  await androidWithYears(page);
  await page.goto("/");
  await expect(page.getByRole("heading", { level: 1, name: "Accueil" })).toBeVisible();
  // No page leads to a new session yet: its button is on « Accueil » and « Séances ».
  await page.evaluate(() => {
    const link = document.createElement("a");
    link.href = "#/sessions/choose/wod";
    document.body.append(link);
    link.click();
  });
  await main(page)
    .getByRole("link", { name: /^Benchmark/ })
    .click();

  const fran = main(page).getByRole("link", { name: /^Fran/ });
  await fran.scrollIntoViewIfNeeded();
  await fits(page);
  const place = await page.evaluate(() => scrollY);
  await fran.click();
  await expect(main(page).getByRole("radio", { name: /^Rx/ })).toBeChecked();
  await fits(page);
  await main(page).getByRole("link", { name: "Retour" }).click();
  await expect(fran).toBeVisible();
  expect(await page.evaluate(() => scrollY)).toBe(place);

  // The history, from the address that the comparison of a session links to.
  await page.evaluate(() => {
    const link = document.createElement("a");
    link.href = "#/sessions/benchmarks/fran/history";
    document.body.append(link);
    link.click();
  });
  await expect(main(page).getByText("Meilleur", { exact: true })).toBeVisible();
  await fits(page);
});
