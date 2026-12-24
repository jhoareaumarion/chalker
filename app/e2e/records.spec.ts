import { expect, type Page, test } from "@playwright/test";
import { androidWithYears } from "./years";

const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const main = (page: Page) => page.getByRole("main");

test("a record is entered, corrected and deleted, and back never returns to a form that was sent", async ({ page }) => {
  const problems: string[] = [];
  page.on("pageerror", (error) => problems.push(error.message));
  const { back } = await androidWithYears(page);
  await page.goto("/");
  await page
    .getByRole("navigation", { name: "Navigation principale" })
    .getByRole("link", { name: "Haltéro", exact: true })
    .click();
  await main(page).getByRole("link", { name: "Enregistrer un max" }).click();
  await expect(title(page, "Enregistrer un max")).toBeFocused();

  await main(page).getByRole("button", { name: "Enregistrer le max" }).click();
  await expect(main(page).getByRole("alert")).toBeFocused();
  await main(page).getByRole("link", { name: "Indique la charge." }).click();
  const load = main(page).getByRole("textbox", { name: "Charge" });
  await expect(load).toBeFocused();
  await main(page).getByRole("combobox", { name: "Lift" }).selectOption({ label: "Deadlift" });
  await load.fill("412,5");
  await main(page).getByRole("button", { name: "Enregistrer le max" }).click();

  await expect(title(page, "Deadlift")).toBeFocused();
  await expect(main(page).getByRole("status")).toContainText("Nouveau PR !");
  await main(page)
    .getByRole("link", { name: /^Modifier le record du 24 déc\. 2026, 412,5 kg$/ })
    .click();
  await load.fill("410.25");
  await main(page).getByRole("button", { name: "Enregistrer les modifications" }).click();
  await expect(main(page).getByRole("strong").filter({ hasText: "410,25 kg, le 24 déc. 2026" })).toBeVisible();

  await main(page)
    .getByRole("link", { name: /410,25 kg$/ })
    .click();
  await main(page).getByRole("link", { name: "Supprimer ce record" }).click();
  await expect(title(page, "Supprimer ce record ?")).toBeFocused();
  await main(page).getByRole("button", { name: "Supprimer" }).click();
  await expect(title(page, "Deadlift")).toBeFocused();
  await expect(main(page).getByText("410,25 kg")).toHaveCount(0);

  await back();
  await expect(title(page, "Haltéro")).toBeVisible();
  expect(problems).toEqual([]);
});
