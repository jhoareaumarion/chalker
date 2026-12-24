import { expect, type Page, test } from "@playwright/test";
import { androidWithYears } from "./years";

// What needs a real layout: the calendar that follows the list, and the place that back returns to. The content of the
// pages is tested without a browser (tests/screens/sessions.test.tsx).

const main = (page: Page) => page.getByRole("main");
const cards = (page: Page) => main(page).locator(".session-fold");
const marked = (page: Page) => main(page).locator(".cal-day.is-shown");
/** From the bottom of the calendar to the top of an element. */
const below = (page: Page, selector: string) =>
  main(page).evaluate((element, inside) => {
    const bottom = element.querySelector(".cal")?.getBoundingClientRect().bottom ?? 0;
    return Math.round((element.querySelector(inside)?.getBoundingClientRect().top ?? 0) - bottom);
  }, selector);

const openList = async (page: Page) => {
  await page.goto("/");
  await page.getByRole("link", { name: "Séances", exact: true }).click();
  await expect(cards(page).first()).toBeAttached();
};

test("the calendar follows the list, leads to a day of years ago, and back returns there", async ({ page }) => {
  await androidWithYears(page);
  await openList(page);

  // At today, below the plans of the next days.
  await expect(marked(page)).toHaveAttribute("aria-current", "date");
  expect(await below(page, ".day-sep.is-today")).toBe(8);
  await expect(cards(page)).toHaveCount(20);

  // The marks move with the list, and the next sessions come before its end.
  await page.mouse.move(180, 500);
  await page.mouse.wheel(0, 1500);
  await expect(marked(page)).not.toHaveAttribute("aria-current", "date");
  await page.evaluate(() => scrollTo(0, document.documentElement.scrollHeight - innerHeight - 300));
  await expect(cards(page)).toHaveCount(40);

  // The arrows show other months without moving the list.
  const scroll = await page.evaluate(() => scrollY);
  await main(page).getByRole("link", { name: "Mois : déplier le calendrier" }).click();
  const before = main(page).getByRole("link", { name: "Période précédente" });
  await before.focus();
  while (await main(page).getByText("Janv. 2024", { exact: true }).isHidden()) await page.keyboard.press("Enter");
  expect(await page.evaluate(() => scrollY)).toBe(scroll);

  // A day that is not in the list yet.
  const day = main(page).getByRole("link", { name: /^mercredi 24 janvier 2024/ });
  await day.click();
  await expect(marked(page)).toHaveAccessibleName(/^mercredi 24 janvier 2024/);
  const card = main(page).locator(".session-fold:has(a:focus)");
  await expect(card).toContainText("Mer. 24 janv. 2024");
  expect((await card.boundingBox())?.y).toBeLessThan(740 / 2 + 60);
  // Without the 700 sessions that came since.
  expect(await cards(page).count()).toBeLessThan(50);

  const place = await page.evaluate(() => scrollY);
  await page.keyboard.press("Enter");
  await expect(main(page).getByText("Mer. 24 janv. 2024")).toBeVisible();
  await main(page).getByRole("link", { name: "Retour" }).click();
  await expect(main(page).getByText("Janv. 2024", { exact: true })).toBeVisible();
  expect(await page.evaluate(() => scrollY)).toBe(place);
  await expect(marked(page)).toHaveAccessibleName(/^mercredi 24 janvier 2024/);

  // The sessions above come as the list goes up, and what is on the screen stays there.
  const few = await cards(page).count();
  while ((await cards(page).count()) === few) {
    const moved = await page.evaluate(async () => {
      const frame = () => new Promise(requestAnimationFrame);
      const all = [...document.querySelectorAll("#contenu .session-fold")];
      const seen = all.find((card) => card.getBoundingClientRect().bottom > innerHeight / 2);
      const top = seen?.getBoundingClientRect().top ?? 0;
      scrollBy(0, -300);
      for (let frames = 0; frames < 20; frames++) await frame();
      return (seen?.getBoundingClientRect().top ?? 0) - top;
    });
    // The browser holds the place to a whole pixel, for each card that takes its height.
    expect(Math.abs(moved - 300)).toBeLessThan(5);
  }

  // The tab leads to the top of the whole list.
  await page.getByRole("link", { name: "Séances", exact: true }).click();
  await expect(main(page).locator(".day-sep").first()).toBeInViewport();
  await expect(main(page).locator(".cards-above")).toHaveCount(0);
  expect(await page.evaluate(() => scrollY)).toBe(0);
  await expect(cards(page)).toHaveCount(20);
});

test("the pages hold at 320 px, with a large text too", async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 700 });
  await androidWithYears(page);
  await openList(page);
  const holds = () =>
    expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(0);
  for (const size of ["100%", "200%"]) {
    await page.evaluate((fontSize) => {
      document.documentElement.style.fontSize = fontSize;
    }, size);
    await holds();
    await main(page).locator(".session-fold:has(.zone-bar) a.stretched", { hasText: "Force" }).first().press("Enter");
    for (const tab of ["Contenu", "Effort", "Corps"]) {
      await main(page).getByRole("link", { name: tab, exact: true }).click();
      await holds();
    }
    await main(page).getByRole("link", { name: "Contenu", exact: true }).click();
    await main(page).getByRole("link", { name: "Refaire un autre jour" }).click();
    await expect(main(page).getByRole("button", { name: "Ajouter une partie" })).toBeVisible();
    await holds();
    await main(page).getByRole("link", { name: "Retour" }).click();
    await main(page).getByRole("link", { name: "Retour" }).click();
  }
});
