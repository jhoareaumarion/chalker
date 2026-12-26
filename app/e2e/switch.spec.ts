import { readFileSync } from "node:fs";
import { expect, type Page, test } from "@playwright/test";
import { Database } from "../src/storage/database";
import { openFile } from "../src/storage/open";
import { siteSwitches } from "../src/storage/tables";
import { nodeSqlite } from "../tests/storage/node";
import { android, type Homelab } from "./android";

// The passage from the site to the app, from the first opening. Its rules and each way it may stop are in tests/switch/:
// this one is for what only a browser shows, the screens one after the other, and the app closed in the middle.

const given = (name: string) =>
  readFileSync(new URL(`../tests/site-copy/from-the-server/${name}.json`, import.meta.url), "utf8");

/** As the site gives it since it knows the switch. */
const copy = "what the site gave";
const exported = JSON.stringify({ ...JSON.parse(given("export")), copy, exportedAt: "2027-01-12T17:03:58.000Z" });

const open = {
  state: "open",
  switchedAt: null as string | null,
  switchedWith: null as string | null,
  deletionFrom: "2027-02-11",
  deletedAt: null,
  undone: null,
  connectedApps: ["polar"],
};
const switched = { ...open, state: "switched", switchedAt: "2027-01-12T17:22:00.000Z", switchedWith: "made" };

const homelab = (more: Partial<Homelab> = {}): Homelab => ({
  answers: {
    "/api/v1/me": { pieces: [JSON.stringify({ site: open })] },
    "/api/v1/export": { pieces: [exported] },
    "/api/v1/export/wearable-records?after=01900000-0000-7000-9000-00000000001a": { pieces: [given("archive")] },
  },
  posts: { switch: [{ status: 200, body: { site: switched } }] },
  ...more,
});

const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const button = (page: Page, name: string) => page.getByRole("button", { name, exact: true });

/** No screen leads there yet. */
const toTheSwitch = (page: Page) =>
  page.evaluate(() => {
    const link = document.body.appendChild(document.createElement("a"));
    link.href = "#/switch";
    link.click();
    link.remove();
  });

test("the logbook goes from the site to the app, with the app closed on the way", async ({ page }) => {
  await page.clock.setFixedTime(new Date("2027-01-12T17:04:00.000Z"));
  const sqlite = nodeSqlite();
  const phone = await android(page, undefined, sqlite, homelab());
  await page.goto("/");
  await expect(button(page, "Passer")).toBeVisible();
  await toTheSwitch(page);
  await button(page, "Commencer").click();
  await expect(title(page, "Tes saisies en attente")).toBeFocused();
  await button(page, "Copier mon carnet").click();
  await expect(title(page, "Ton carnet est copié")).toBeFocused();
  await button(page, "Continuer").click();
  await expect(title(page, "Sauvegarder ton carnet")).toBeVisible();

  // Closed there: what is done stays done, and the copy is not a logbook to note in.
  await page.addInitScript(() => {
    (window as unknown as { phone: { homelab: { name: string } } }).phone.homelab.name = "athlete@exemple.fr";
  });
  await page.reload();
  await expect(title(page, "Ton passage à l’appli")).toBeVisible();
  await expect(page.getByRole("navigation", { name: "Navigation principale" })).toHaveCount(0);
  await button(page, "Continuer").click();
  await button(page, "Voir ma clé").click();
  const key = (await page.locator(".recovery-key").innerText()).trim().split(/\s+/);
  await page.getByRole("checkbox", { name: "Ma clé est en lieu sûr" }).check();
  await button(page, "Continuer").click();
  await expect(title(page, "Vérifie ta clé")).toBeVisible();
  for (const field of await page.getByRole("textbox").all()) {
    const group = Number(
      (await field.evaluate((one: HTMLInputElement) => one.labels?.[0]?.textContent))?.match(/\d/)?.[0],
    );
    await field.fill(key[group - 1] ?? "");
  }
  await button(page, "Terminer").click();

  await expect(title(page, "Passer à l’appli ?")).toBeFocused();
  await expect(page.getByText("À partir du 11 févr. 2027,")).toBeVisible();
  await button(page, "Passer à l’appli").click();
  await expect(title(page, "Ton carnet est dans l’appli")).toBeFocused();
  expect((await phone.posted()).map(({ to, body }) => [to, JSON.parse(body)])).toEqual([
    ["switch", { copy, backup: "made" }],
  ]);
  await button(page, "Aller à l’accueil").click();
  await expect(title(page, "Accueil")).toBeVisible();
  await page.reload();
  await expect(title(page, "Accueil")).toBeVisible();

  const data = new Database(await openFile(sqlite));
  expect(await data.count("sessions")).toBe(4);
  expect(await data.all(siteSwitches)).toMatchObject([{ first: true, switchedAt: switched.switchedAt }]);
  await data.close();
});
