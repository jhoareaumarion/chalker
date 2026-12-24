import { expect, type Page, test } from "@playwright/test";
import { androidWithYears } from "./years";

const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const main = (page: Page) => page.getByRole("main");
const section = (page: Page, name: string) =>
  main(page).getByRole("navigation", { name: "Rubriques d’Haltéro" }).getByRole("link", { name, exact: true });

test("the board leads to a lift and back where it was, then to « Lifts » and « Progrès »", async ({ page }) => {
  const problems: string[] = [];
  page.on("pageerror", (error) => problems.push(error.message));
  await androidWithYears(page);
  await page.goto("/");
  await page
    .getByRole("navigation", { name: "Navigation principale" })
    .getByRole("link", { name: "Haltéro", exact: true })
    .click();
  await expect(title(page, "Haltéro")).toBeFocused();

  const lift = main(page).getByRole("link", { name: "Deadlift", exact: true });
  await lift.scrollIntoViewIfNeeded();
  const scrolled = await page.evaluate(() => scrollY);
  await lift.press("Enter");
  await expect(title(page, "Deadlift")).toBeFocused();
  await main(page).getByRole("link", { name: "3RM", exact: true }).click();
  await expect(main(page).getByRole("link", { name: "3RM", exact: true })).toHaveAttribute("aria-current", "page");
  await main(page).getByRole("link", { name: "Haltéro", exact: true }).click();
  await expect(title(page, "Haltéro")).toBeVisible();
  expect(await page.evaluate(() => scrollY)).toBe(scrolled);

  await section(page, "Lifts").click();
  await main(page).getByRole("searchbox", { name: "Filtrer par nom" }).fill("squat");
  await expect(main(page).getByRole("status")).toContainText("contiennent « squat »");
  await section(page, "Progrès").click();
  await expect(section(page, "Progrès")).toHaveAttribute("aria-current", "page");
  await expect(main(page).getByRole("img", { name: /^Ton poids, moyenne sur 7 jours/ })).toBeVisible();
  expect(problems).toEqual([]);
});
