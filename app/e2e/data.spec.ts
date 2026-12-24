import { expect, test } from "@playwright/test";
import type * as Storage from "../src/storage/storage";
import { androidWithYears } from "./years";

test("the built app opens on made-up years, on their day", async ({ page }) => {
  const { sqlite } = await androidWithYears(page);
  await page.goto("/");
  await expect(page.getByRole("heading", { level: 1, name: "Accueil" })).toBeVisible();
  await expect(page.getByRole("alert")).toHaveCount(0);
  expect(await page.evaluate(() => new Date().toISOString())).toBe("2026-12-24T11:00:00.000Z");
  const file = await sqlite.open("chalker");
  const [plans] = await file.query("select count(*) as n from sessions where performed_on = '2026-12-24'");
  await file.close();
  expect(plans?.n).toBe(1);
});

test("the development server has the made-up years", async ({ page }) => {
  await page.goto("http://localhost:4174/");
  const held = await page.evaluate(async () => {
    const address = "/src/storage/storage.ts"; // of the server, not of this test
    const { database }: typeof Storage = await import(address);
    return (await (await database()).movements()).size;
  });
  expect(held).toBeGreaterThan(100);
});
