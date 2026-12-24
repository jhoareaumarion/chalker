import { expect, type Page, test } from "@playwright/test";
import { android } from "./android";

const important = { availability: 2, priority: 5 };
const button = (page: Page, name: string) => page.getByRole("button", { name, exact: true });
const accueil = (page: Page) => page.getByRole("heading", { level: 1, name: "Accueil" });

test("an important version is offered on Accueil, downloaded, then installed when asked", async ({ page }) => {
  const phone = await android(page, important);
  await page.goto("/");
  const offer = page.getByRole("status");
  await expect(offer).toContainText("Mise à jour importante");
  await expect(offer).toContainText("Ton carnet reste sur ce téléphone");

  // Accueil and nowhere else.
  const nav = page.getByRole("navigation");
  await nav.getByRole("link", { name: "Skills" }).click();
  await expect(offer).toBeHidden();
  await phone.back();

  await button(page, "Mettre à jour").press("Enter");
  await expect(page.getByText("Téléchargement en cours")).toBeVisible();
  await expect(accueil(page)).toBeFocused();
  await expect(page.getByRole("progressbar")).toHaveCount(0);
  await phone.progress({ status: 2, done: 12e6, total: 28e6 });
  await expect(page.getByRole("progressbar", { name: "12 Mo téléchargés sur 28" })).toBeVisible();
  await expect(page.getByText("12 / 28 Mo")).toBeVisible();
  await expect(page.getByRole("status")).toHaveCount(0);

  await phone.progress({ status: 11 });
  await expect(offer).toContainText("Chalker doit redémarrer pour l’installer.");
  expect(await phone.calls()).not.toContain("restart");
  await button(page, "Redémarrer").press("Enter");
  await expect.poll(phone.calls).toContain("restart");
});

test("« Plus tard » lasts until the next day, even when the app is opened again", async ({ page }) => {
  await page.clock.install({ time: new Date("2026-12-23T18:04:00+01:00") });
  const phone = await android(page, important);
  await page.goto("/");
  await button(page, "Plus tard").press("Enter");
  await expect(page.getByRole("status")).toBeHidden();
  await expect(accueil(page)).toBeFocused();

  const asked = async () => (await phone.calls()).filter((call) => call === "check").length;
  await phone.leaveAndReturn();
  await expect.poll(asked).toBeGreaterThan(1);
  await expect(page.getByRole("status")).toBeHidden();
  await page.reload();
  await expect.poll(asked).toBeGreaterThan(0);
  await expect(page.getByRole("status")).toBeHidden();

  await page.clock.setFixedTime(new Date("2026-12-24T07:00:00+01:00"));
  await phone.leaveAndReturn();
  await expect(page.getByRole("status")).toContainText("Mise à jour importante");
});

test("a download that fails says why, and can be tried again", async ({ page }) => {
  const phone = await android(page, important);
  await page.goto("/");
  await button(page, "Mettre à jour").click();
  await phone.progress({ status: 5, error: -2 });
  const failure = page.getByRole("alert");
  await expect(failure).toContainText("La mise à jour n’a pas été téléchargée");
  await expect(failure).toContainText("Vérifie ton réseau");
  await button(page, "Réessayer").click();
  await phone.progress({ status: 5, error: -6 });
  await expect(failure).toContainText("mets Chalker à jour dans Google Play");
  await phone.answers(0);
  await button(page, "Réessayer").click();
  await expect(failure).toBeHidden();
});

test("nothing shows without Google Play, or for an app installed from an APK", async ({ page }) => {
  const problems: string[] = [];
  page.on("console", (message) => message.type() !== "log" && problems.push(message.text()));
  page.on("pageerror", (error) => problems.push(error.message));
  const phone = await android(page);
  await page.goto("/");
  await expect.poll(phone.calls).toContain("check");
  await page.getByRole("navigation").getByRole("link", { name: "Profil" }).click();
  await phone.back();
  await expect(accueil(page)).toBeVisible();
  await expect(page.locator(".alert")).toHaveCount(0);
  expect(problems).toEqual([]);
});

test("nothing shows during a session, and the offer waits for its end", async ({ page, baseURL }) => {
  // The page of the development server gives the switch of the run (#1119).
  const phone = await android(page, important);
  await page.goto(`${baseURL}/`.replace("4173", "4174"));
  const session = (now: string | null) =>
    page.evaluate(
      async ([file, value]) => (await import(String(file))).sessionInProgress.set(value),
      ["/src/sessionInProgress.ts", now],
    );
  await expect(page.getByRole("status")).toBeVisible();
  await session("made-up");
  await expect(page.locator(".alert")).toHaveCount(0);
  const offers = async () => (await phone.calls()).filter((call) => !call.startsWith("Backup."));
  const asked = (await offers()).length;
  await phone.leaveAndReturn();
  await phone.progress({ status: 11 });
  await expect(page.locator(".alert")).toHaveCount(0);
  expect(await offers()).toHaveLength(asked);
  await session(null);
  await expect(page.getByRole("status")).toBeVisible();
});
