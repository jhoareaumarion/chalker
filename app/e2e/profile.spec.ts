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
