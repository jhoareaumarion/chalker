import { expect, test } from "@playwright/test";

test("the app opens, with nothing from elsewhere", async ({ page, baseURL }) => {
  const problems: string[] = [];
  const requests: string[] = [];
  page.on("console", (message) => message.type() !== "log" && problems.push(message.text()));
  page.on("pageerror", (error) => problems.push(error.message));
  page.on("request", (request) => requests.push(request.url()));

  await page.goto("/");

  await expect(page.getByRole("heading", { name: "Chalker" })).toBeVisible();
  // The design system is there: its background, and an icon with its drawing.
  await expect(page.locator("body")).toHaveCSS("background-color", "rgb(243, 239, 230)");
  const icon = await page.locator("svg.icon use").evaluate((use: SVGUseElement) => use.getBBox().width);
  expect(icon).toBeGreaterThan(0);
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(360);

  expect(requests.filter((url) => !url.startsWith(`${baseURL}/`))).toEqual([]);
  expect(problems).toEqual([]);
});
