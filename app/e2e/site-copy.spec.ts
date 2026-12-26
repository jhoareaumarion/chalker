import { readFileSync } from "node:fs";
import { expect, type Page, test } from "@playwright/test";
import { runDraft } from "../src/data/sessionDrafts";
import { Decimal } from "../src/rules/decimal";
import { Database, remove, save } from "../src/storage/database";
import { newId } from "../src/storage/ids";
import { openFile } from "../src/storage/open";
import type { Sqlite } from "../src/storage/sqlite";
import { athletes, bodyWeights, sessionDrafts, sessions, siteCopies } from "../src/storage/tables";
import { nodeSqlite } from "../tests/storage/node";
import { android, begun, type Homelab } from "./android";

// The copy of the logbook of the site, on what the server really answers (AppExportTests writes it).

const given = (name: string) =>
  readFileSync(new URL(`../tests/site-copy/from-the-server/${name}.json`, import.meta.url), "utf8");
const exported = given("export");

/** A homelab that answers the export with `text`, in two pieces. */
const answering = (text = exported): Homelab => ({
  name: "athlete@exemple.fr",
  answers: {
    "/api/v1/export": { pieces: [text.slice(0, 5000), text.slice(5000)] },
    "/api/v1/export/wearable-records?after=01900000-0000-7000-9000-00000000001a": { pieces: [given("archive")] },
  },
});
const failing = (answer: NonNullable<Homelab["answers"]>[string]): Homelab => ({
  name: "athlete@exemple.fr",
  answers: { "/api/v1/export": answer },
});

const title = (page: Page, name: string) => page.getByRole("heading", { level: 1, name, exact: true });
const button = (page: Page, name: string) => page.getByRole("button", { name, exact: true });
const tabs = (page: Page) => page.getByRole("navigation", { name: "Navigation principale" });
const row = (page: Page, term: string) =>
  page.locator("dl > div").filter({ has: page.getByText(term, { exact: true }) });

/** The way to this copy is the switch now, for who has lost their key (e2e/switch.spec.ts): its own screens are here. */
const follow = (page: Page, href: string) =>
  page.evaluate((address) => {
    const link = document.body.appendChild(document.createElement("a"));
    link.href = address;
    link.click();
    link.remove();
  }, href);

/** From the first arrival, or from Profil: the sign-in, which opens the copy. */
const signIn = async (page: Page) => {
  const skip = button(page, "Passer");
  await expect(
    page.getByRole("link", { name: /Passer du site à l’appli|Reprendre mon carnet du site/ }).or(skip),
  ).toBeVisible();
  if (await skip.isVisible()) {
    await skip.click();
    await button(page, "Commencer").click();
  }
  await follow(page, "#/import/sign-in");
  await button(page, "Me connecter").click();
};

const inData = async <Result>(sqlite: Sqlite, does: (database: Database) => Promise<Result>) => {
  const database = new Database(await openFile(sqlite));
  try {
    return await does(database);
  } finally {
    await database.close();
  }
};
const sessionsIn = (sqlite: Sqlite) => inData(sqlite, async (database) => (await database.all(sessions)).length);

/** The app as the first copy leaves it. */
async function copied(page: Page, homelab = answering()) {
  const sqlite = nodeSqlite();
  const phone = await android(page, undefined, sqlite, homelab);
  await page.goto("/");
  await signIn(page);
  await expect(title(page, "Ton carnet est copié")).toBeVisible();
  return { sqlite, phone };
}

async function toItsPage(page: Page) {
  await button(page, "Continuer").click();
  await button(page, "Continuer sans sauvegarde").click();
  await button(page, "Aller à l’accueil").click();
  await tabs(page).getByRole("link", { name: "Profil", exact: true }).click();
  await follow(page, "#/profile/site-copy");
  await expect(title(page, "Carnet du site")).toBeVisible();
}

test("the logbook of the site comes, is checked and shown, then the app opens on it", async ({ page }) => {
  const { sqlite, phone } = await copied(page);
  await expect(title(page, "Ton carnet est copié")).toBeFocused();
  await expect(page.getByRole("status")).toContainText("Tout correspond au site");
  for (const [term, value] of [
    ["Séances", "4"],
    ["Records", "4"],
    ["PRs", "2"],
    ["Charge totale", "807,5 kg"],
    ["Mouvements ajoutés", "2"],
    ["Nuits et activités", "2"],
  ] as const) {
    await expect(row(page, term)).toContainText(value);
  }
  await expect(page.getByText("Skills acquis")).toHaveCount(0); // none
  await expect(tabs(page)).toHaveCount(0);
  await phone.back();
  await expect(title(page, "Ton carnet est copié")).toBeVisible();

  const arrival = () => page.evaluate(() => localStorage.getItem("arrival"));
  expect(await arrival()).toContain("choice");
  await button(page, "Continuer").click();
  await button(page, "Continuer sans sauvegarde").click();
  await expect(title(page, "Ton carnet est prêt")).toBeFocused();
  await button(page, "Aller à l’accueil").click();
  await expect(title(page, "Accueil")).toBeVisible();
  expect(await arrival()).toBe(null); // the first arrival is over, also after everything is erased
  expect(await phone.backIsOurs()).toBe(false);
  await page.reload();
  await expect(title(page, "Accueil")).toBeVisible();
  expect(await sessionsIn(sqlite)).toBe(4);
});

test("a copy under way says what it does, and stops when asked", async ({ page }) => {
  const sqlite = nodeSqlite();
  const phone = await android(page, undefined, sqlite, failing({ pieces: [exported.slice(0, 5000)], waits: true }));
  await page.addInitScript(() => {
    const locks: string[] = [];
    const request = async () => {
      locks.push("held");
      return { release: async () => void locks.push("released") };
    };
    Object.assign(window, { locks });
    Object.defineProperty(navigator, "wakeLock", { value: { request } });
  });
  await page.goto("/");
  await signIn(page);
  await expect(title(page, "Copie de ton carnet")).toBeVisible();
  await expect(page.getByRole("progressbar")).toHaveAccessibleName("0\u00a0Mo téléchargés sur 1");
  // The screen stays on, also once the athlete has left the app and come back.
  const locks = () => page.evaluate(() => (window as unknown as { locks: string[] }).locks);
  expect(await locks()).toEqual(["held"]);
  await page.evaluate(() => document.dispatchEvent(new Event("visibilitychange")));
  await expect.poll(locks).toEqual(["held", "held"]);
  await phone.back();
  await expect(title(page, "Copie de ton carnet")).toBeVisible();
  await button(page, "Arrêter").click();
  await expect.poll(locks).toContain("released");
  await expect(title(page, "Par où commencer ?")).toBeVisible();

  // The next one waits until the first has tidied up.
  await phone.homelabIs(answering());
  await signIn(page);
  await expect(title(page, "Ton carnet est copié")).toBeVisible();
  expect(await sessionsIn(sqlite)).toBe(4);
});

const failures: [string, Homelab, string, string, string][] = [
  [
    "the network",
    failing({ pieces: [exported.slice(0, 5000)], cut: "offline" }),
    "Le réseau a coupé",
    "Mo reçus sur",
    "Réessayer",
  ],
  [
    "a cut without a word",
    failing({ pieces: [exported.slice(0, 5000)] }),
    "Le réseau a coupé",
    "Mo reçus sur",
    "Réessayer",
  ],
  [
    "a site that is down",
    failing({ problem: "unavailable" }),
    "Le site ne répond pas",
    "dans quelques minutes",
    "Réessayer",
  ],
  [
    "a session that has ended",
    failing({ problem: "signed-out" }),
    "Ta connexion a expiré",
    "Connecte-toi",
    "Me connecter",
  ],
  [
    "another format",
    failing({ pieces: ['{"format":2}'] }),
    "Version trop ancienne",
    "Mets Chalker à jour",
    "Mettre à jour",
  ],
  [
    "something else",
    failing({ pieces: ["<!doctype html><p>Bonjour"] }),
    "La copie n’a pas abouti",
    "n’a pas pu lire",
    "Réessayer",
  ],
  [
    "an address that is not there",
    failing({ status: 404, pieces: ["{}"] }),
    "La copie n’a pas abouti",
    "n’a pas pu lire",
    "Réessayer",
  ],
];
for (const [what, homelab, why, note, does] of failures) {
  test(`a copy stopped by ${what} says so and leaves nothing`, async ({ page }) => {
    const sqlite = nodeSqlite();
    const phone = await android(page, undefined, sqlite, homelab);
    await page.goto("/");
    await signIn(page);
    await expect(title(page, "La copie s’est arrêtée")).toBeFocused();
    const alert = page.getByRole("alert");
    await expect(alert).toContainText(why);
    await expect(alert).toContainText(note);
    await expect(alert).toContainText("Rien n’a été gardé sur ce téléphone");
    await expect(button(page, does)).toBeVisible();
    await phone.back();
    await expect(title(page, "Par où commencer ?")).toBeVisible();
    expect(await inData(sqlite, async (database) => (await database.all(athletes)).length)).toBe(0);
  });
}

test("a copy that failed is tried again from its screen, signing in when it has to", async ({ page }) => {
  const phone = await android(page, undefined, nodeSqlite(), failing({ problem: "signed-out" }));
  await page.goto("/");
  await signIn(page);
  await expect(page.getByRole("alert")).toContainText("Ta connexion a expiré");
  await phone.homelabIs(failing({ problem: "unavailable" }));
  await button(page, "Me connecter").click();
  await expect(page.getByRole("alert")).toContainText("Le site ne répond pas");
  await phone.homelabIs(answering());
  await button(page, "Réessayer").click();
  await expect(title(page, "Ton carnet est copié")).toBeVisible();
});

test("an account without a logbook copies nothing", async ({ page }) => {
  const phone = await android(page, undefined, nodeSqlite(), failing({ problem: "unknown-athlete" }));
  await page.goto("/");
  await signIn(page);
  await expect(title(page, "Ton carnet du site est vide")).toBeVisible();
  await expect(page.getByText("Le compte athlete@exemple.fr n’a aucune séance")).toBeVisible();
  await phone.homelabIs(answering());
  await button(page, "Utiliser un autre compte").click();
  await expect(title(page, "Ton carnet est copié")).toBeVisible();
});

test("a difference is named, and the copy is kept only when asked", async ({ page }) => {
  const document = JSON.parse(exported);
  const one = document.records.findIndex((r: { movementId: string }) => r.movementId.endsWith("0004"));
  document.records.splice(one, 1);
  const sqlite = nodeSqlite();
  const phone = await android(page, undefined, sqlite, answering(JSON.stringify(document)));
  await page.goto("/");
  await signIn(page);
  await expect(title(page, "Ton carnet est copié, avec 3 différences")).toBeFocused();
  await expect(page.getByRole("alert").or(page.locator(".alert"))).toContainText("3 points à vérifier");
  await expect(row(page, "Manquant")).toContainText("Pull-up, 1RM");
  await phone.back();
  await expect(title(page, "Ton carnet est copié, avec 3 différences")).toBeVisible();
  expect(await inData(sqlite, async (database) => (await database.all(athletes)).length)).toBe(0);

  await button(page, "Copier à nouveau").click();
  await expect(title(page, "Ton carnet est copié, avec 3 différences")).toBeVisible();
  await button(page, "Garder cette copie").click();
  await expect(title(page, "Ton carnet est copié")).toBeVisible();
  await expect(page.getByText("Tout correspond au site")).toHaveCount(0);
  await toItsPage(page);
  await expect(row(page, "Vérification")).toContainText("3 différences : Records, PRs, Charges");
});

test("a new copy replaces the first one, after a question", async ({ page }) => {
  const { sqlite, phone } = await copied(page);
  await toItsPage(page);
  await expect(row(page, "Vérification")).toContainText("Tout correspond");
  const document = JSON.parse(exported);
  document.sessions = document.sessions.filter((s: { performedOn: string }) => s.performedOn !== "2026-01-06");
  document.check.counts.sessions--;
  await phone.homelabIs(answering(JSON.stringify(document)));

  await button(page, "Importer à nouveau").click();
  const dialog = page.getByRole("dialog");
  await expect(dialog).toContainText("Remplacer la copie ?");
  await expect(dialog).not.toContainText("en cours de saisie");
  await phone.back();
  await expect(dialog).toHaveCount(0);
  await button(page, "Importer à nouveau").click();
  await dialog.getByRole("button", { name: "Remplacer la copie" }).click();
  await expect(page.getByRole("status")).toContainText("Copie à jour");
  await expect(page.getByRole("status")).toContainText("1 séance de moins. Tout correspond au site.");
  expect(await sessionsIn(sqlite)).toBe(3);

  // Without network, what is here stays.
  await phone.homelabIs(failing({ problem: "offline" }));
  await button(page, "Importer à nouveau").click();
  await dialog.getByRole("button", { name: "Remplacer la copie" }).click();
  await expect(page.getByRole("alert")).toContainText("Pas de réseau");
  await expect(page.getByRole("alert")).toContainText("n’a pas changé");
  expect(await sessionsIn(sqlite)).toBe(3);
  await phone.back();
  await expect(title(page, "Profil")).toBeVisible();
});

test("what was noted in the app since is counted before it is erased", async ({ page }) => {
  const { sqlite } = await copied(page);
  await toItsPage(page);
  await inData(sqlite, async (database) => {
    const [copy] = await database.all(siteCopies);
    const [first] = await database.all(sessions, "is_planned = 0");
    if (!copy || !first) throw new Error("There is no copy");
    const now = new Date(Date.parse(copy.copiedAt) + 1000).toISOString();
    const noted = { ...first, parts: [], plannedSets: [], createdAt: now, updatedAt: now };
    await database.write(
      save(sessions, { ...noted, id: newId() }),
      save(sessions, { ...noted, id: newId() }),
      save(sessionDrafts, { id: "new", content: "{}" }),
      save(sessionDrafts, { id: runDraft(first.id), content: "{}" }),
    );
  });
  const dialog = page.getByRole("dialog");
  // The progress of a run is never erased.
  await button(page, "Importer à nouveau").click();
  await expect(dialog).toContainText("Termine d’abord ta séance");
  await expect(dialog.getByRole("button")).toHaveText(["Fermer"]);
  await button(page, "Fermer").click();
  await expect(dialog).toHaveCount(0);
  await inData(sqlite, async (database) => {
    const runs = await database.all(sessionDrafts, "id <> 'new'");
    await database.write(...runs.map(({ id }) => remove(sessionDrafts, id)));
  });
  await button(page, "Importer à nouveau").click();
  await expect(dialog).toContainText("2 séances seront effacées");
  await expect(dialog).toContainText("depuis la dernière copie");
  await expect(dialog).toContainText("Une séance en cours de saisie sera effacée.");
  await dialog.getByRole("button", { name: "Effacer et remplacer" }).click();
  await expect(page.getByRole("status")).toContainText("Copie à jour");
  expect(await sessionsIn(sqlite)).toBe(4);
});

test("a logbook begun in the app is never replaced without a word", async ({ page }) => {
  const sqlite = await begun(nodeSqlite());
  const now = new Date().toISOString();
  const weight = {
    id: newId(),
    weightKg: Decimal.of("70"),
    source: null,
    sourceAt: null,
    fatMassKg: null,
    muscleMassKg: null,
    measuredOn: "2026-12-01",
    measuredAt: null,
    createdAt: now,
    updatedAt: now,
  };
  await inData(sqlite, (database) => database.write(save(bodyWeights, weight)));
  await android(page, undefined, sqlite, answering());
  await page.goto("/");
  await tabs(page).getByRole("link", { name: "Profil", exact: true }).click();
  await signIn(page);
  const dialog = page.getByRole("dialog");
  await expect(dialog).toContainText("1 saisie sera effacée");
  await expect(dialog).not.toContainText("en cours de saisie");
  await dialog.getByRole("button", { name: "Annuler" }).click();
  await expect(title(page, "Profil")).toBeVisible();
  await signIn(page);
  await dialog.getByRole("button", { name: "Effacer et remplacer" }).click();
  await expect(title(page, "Ton carnet est copié")).toBeVisible();
});

test("a session being typed is never erased without a word, and does not come back", async ({ page }) => {
  const sqlite = await begun(nodeSqlite());
  const drafts = () => inData(sqlite, async (database) => (await database.all(sessionDrafts)).length);
  const type = async () => {
    await page.evaluate(() => {
      const link = document.createElement("a");
      link.href = "#/sessions/choose/wod";
      document.body.append(link);
      link.click();
      link.remove();
    });
    await page.getByRole("link", { name: "Libre" }).click();
    await page.getByRole("link", { name: "AMRAP" }).click();
    await expect.poll(drafts).toBe(1);
  };
  const dialog = page.getByRole("dialog");
  const only = "Une séance en cours de saisie sera effacée";
  const toProfile = () => tabs(page).getByRole("link", { name: "Profil", exact: true }).click();
  await android(page, undefined, sqlite, answering());
  await page.goto("/");
  await expect(title(page, "Accueil")).toBeVisible();

  // A logbook begun here: the copy itself asks.
  await type();
  await toProfile();
  await signIn(page);
  await expect(dialog).toContainText(only);
  await dialog.getByRole("button", { name: "Annuler" }).click();
  await expect(title(page, "Profil")).toBeVisible();
  expect(await drafts()).toBe(1);
  await signIn(page);
  await dialog.getByRole("button", { name: "Effacer et remplacer" }).click();
  await expect(title(page, "Ton carnet est copié")).toBeVisible();
  // The page it was typed on is closed: nothing writes it again.
  await page.waitForTimeout(400);
  expect(await drafts()).toBe(0);

  // One that was copied: its page asks.
  await button(page, "Continuer").click();
  await button(page, "Continuer sans sauvegarde").click();
  await button(page, "Aller à l’accueil").click();
  await type();
  await toProfile();
  await follow(page, "#/profile/site-copy");
  await button(page, "Importer à nouveau").click();
  await expect(dialog).toContainText(only);
  await dialog.getByRole("button", { name: "Effacer et remplacer" }).click();
  await expect(page.getByRole("status")).toContainText("Copie à jour");
  await page.waitForTimeout(400);
  expect(await drafts()).toBe(0);
});
