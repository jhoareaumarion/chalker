import { expect, type Page, test } from "@playwright/test";
import { android } from "./android";
import { androidWithYears } from "./years";

const main = (page: Page) => page.getByRole("main");
const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const tab = (page: Page, name: string) =>
  page.getByRole("navigation", { name: "Navigation principale" }).getByRole("link", { name, exact: true });

/** Follows a link to a page, as a screen of a later milestone will have. */
const follow = (page: Page, href: string) =>
  page.evaluate((address) => {
    const link = document.createElement("a");
    link.href = address;
    document.querySelector("#contenu")?.append(link);
    link.click();
    link.remove();
  }, href);

/** Makes the page on screen longer than the screen, and leaves it scrolled. */
const scrolled = (page: Page, top: number) =>
  page.evaluate((to) => {
    document.querySelector("#contenu")?.insertAdjacentHTML("beforeend", "<p><br></p>".repeat(100));
    scrollTo(0, to);
  }, top);

test("the app opens, with nothing from elsewhere", async ({ page, baseURL }) => {
  const problems: string[] = [];
  const requests: string[] = [];
  page.on("console", (message) => message.type() !== "log" && problems.push(message.text()));
  page.on("pageerror", (error) => problems.push(error.message));
  page.on("request", (request) => requests.push(request.url()));

  await androidWithYears(page);
  await page.goto("/");

  await expect(title(page, "Accueil")).toBeVisible();
  // The design system is there: its background, and an icon with its drawing.
  await expect(page.locator("body")).toHaveCSS("background-color", "rgb(243, 239, 230)");
  const icon = await page
    .locator("svg.icon use")
    .first()
    .evaluate((use: SVGUseElement) => use.getBBox().width);
  expect(icon).toBeGreaterThan(0);

  for (const name of ["Séances", "Haltéro", "Skills", "Profil"]) {
    await tab(page, name).click();
    await expect(title(page, name)).toBeVisible();
  }
  expect(requests.filter((url) => !url.startsWith(`${baseURL}/`))).toEqual([]);
  expect(problems).toEqual([]);
});

for (const width of [320, 390]) {
  test(`the tabs hold at ${width} px, with a large text too`, async ({ page }) => {
    await page.setViewportSize({ width, height: 700 });
    await androidWithYears(page);
    await page.goto("/");
    for (const size of ["100%", "200%"]) {
      await page.evaluate((fontSize) => {
        document.documentElement.style.fontSize = fontSize;
      }, size);
      for (const name of ["Accueil", "Séances", "Haltéro", "Skills", "Profil"]) {
        await tab(page, name).click();
        await expect(title(page, name)).toBeVisible();
        expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(width);
      }
    }
  });
}

test("the tabs are reached with the keyboard, and the title of the page is said", async ({ page }) => {
  await android(page);
  await page.goto("/");
  // The key would be lost before the first render, which may come after the page is loaded.
  const skip = page.getByRole("link", { name: "Aller au contenu" });
  await expect(skip).toBeAttached();
  await page.keyboard.press("Tab");
  await expect(skip).toBeFocused();
  await tab(page, "Haltéro").press("Enter");
  await expect(title(page, "Haltéro")).toBeFocused();
  await expect(tab(page, "Haltéro")).toHaveAttribute("aria-current", "page");
  await expect(page.locator("nav [aria-current]")).toHaveCount(1);
  await expect(page.getByRole("main")).toHaveCount(1);
});

test("back goes from a page to its tab, from a tab to Accueil, then is left to Android", async ({ page }) => {
  const phone = await android(page);
  await page.goto("/");
  await expect(title(page, "Accueil")).toBeVisible();
  expect(await phone.backIsOurs()).toBe(false);

  await tab(page, "Séances").click();
  await tab(page, "Profil").click();
  await expect.poll(phone.backIsOurs).toBe(true);
  // Profil is read: what came after the scroll, above it, would move it.
  await expect(main(page).getByRole("heading", { name: "Sexe" })).toBeVisible();
  await scrolled(page, 500);
  await follow(page, "#/profile/later");
  await follow(page, "#/profile/later/still");
  await expect(title(page, "Chalker")).toBeFocused();
  await expect(tab(page, "Profil")).toHaveAttribute("aria-current", "page");
  expect(await page.evaluate(() => scrollY)).toBe(0);

  // The arrow of the page does the same.
  await page.getByRole("link", { name: "Retour" }).click();
  await expect(title(page, "Chalker")).toBeVisible();
  await phone.back();
  await expect(title(page, "Profil")).toBeFocused();
  expect(await page.evaluate(() => scrollY)).toBe(500);

  await phone.back();
  await expect(title(page, "Accueil")).toBeVisible();
  await expect.poll(phone.backIsOurs).toBe(false);
});

test("nothing is drawn under the clock of the phone", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 700 });
  await android(page);
  const chromium = await page.context().newCDPSession(page);
  await chromium.send("Emulation.setSafeAreaInsetsOverride", { insets: { top: 50, bottom: 30 } });
  await page.goto("/");
  const top = (selector: string) => page.locator(selector).evaluate((element) => element.getBoundingClientRect().top);

  expect(await top("#contenu h1")).toBeGreaterThan(50);
  // As the pages of a later milestone will have.
  await page.evaluate(() => {
    document.querySelector("#contenu")?.insertAdjacentHTML(
      "beforeend",
      `<nav class="anchor-bar">Rubriques</nav>${"<p><br></p>".repeat(100)}
      <dialog class="dialog stack">Question</dialog>`,
    );
    scrollTo(0, 900);
  });
  expect(await top(".anchor-bar")).toBe(50);
  // The page passes behind the band that holds the clock.
  expect(await page.evaluate(() => getComputedStyle(document.body, "::before").height)).toBe("50px");
  await page.locator("dialog").evaluate((dialog: HTMLDialogElement) => dialog.showModal());
  expect(await top("dialog")).toBeGreaterThanOrEqual(50);
});
