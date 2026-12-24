import { expect, test } from "@playwright/test";
import { androidWithYears } from "./years";

// The links of the tree are drawn in the SVG: only a browser follows them.
test("a skill opens from the tree, and back returns to the same place of it", async ({ page }) => {
  await androidWithYears(page);
  await page.goto("/");
  await page.getByRole("navigation").getByRole("link", { name: "Skills" }).click();
  const main = page.getByRole("main");
  const node = main.locator(".tree a.node").nth(9);
  await node.scrollIntoViewIfNeeded();
  const scroll = await page.evaluate(() => scrollY);
  expect(scroll).toBeGreaterThan(0);

  const name = (await node.getAttribute("aria-label"))?.split("\u00a0:")[0] ?? "";
  await node.click();
  await expect(main.getByRole("heading", { level: 1, name })).toBeFocused();
  await main.getByRole("link", { name: "Skills" }).waitFor();

  await page.evaluate(() => {
    const back = document.body.appendChild(document.createElement("a"));
    back.href = "#back";
    back.click();
    back.remove();
  });
  await expect(main.getByRole("heading", { level: 1, name: "Skills" })).toBeVisible();
  expect(await page.evaluate(() => scrollY)).toBe(scroll);
});
