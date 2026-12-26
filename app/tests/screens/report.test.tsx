// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { followAccount } from "../../src/account/account";
import { catalogues } from "../../src/catalogues";
import { logbook } from "../../src/logbook";
import { followLinks, places, restart } from "../../src/navigation";
import { followReports, reports } from "../../src/reports/reports";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { fill } from "../storage/made-up";
import { nodeSqlite } from "../storage/node";

// « Signaler un bug » (#1134), on a real database and a phone made up here.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));
vi.mock("../../src/clock", async (original) => ({
  ...(await original<typeof import("../../src/clock")>()),
  timeZone: () => "Europe/Paris",
}));
vi.mock("@capacitor/core", async (original) => ({
  ...(await original<typeof import("@capacitor/core")>()),
  Capacitor: { isNativePlatform: () => true },
}));

const phone = vi.hoisted(() => ({
  name: "zz-compte@exemple.fr" as string | undefined,
  changed: (_: { name?: string }) => {},
  posts: [] as Record<string, string>[],
  answer: (): { status: number } | { code: string } => ({ status: 204 }),
}));
vi.mock("../../src/account/phone", () => ({
  phone: {
    open: async () => (phone.name === undefined ? {} : { name: phone.name }),
    signIn: async () => {
      phone.name = "zz-compte@exemple.fr";
      phone.changed({ name: phone.name });
      return { result: "signed-in", name: phone.name };
    },
    addListener: async (_: string, listener: typeof phone.changed) => {
      phone.changed = listener;
    },
    post: async ({ to, body }: { to: string; body: string }) => {
      expect(to).toBe("report");
      phone.posts.push(JSON.parse(body));
      const answer = phone.answer();
      if ("code" in answer) throw Object.assign(new Error(answer.code), { code: answer.code });
      return { ...answer, body: "" };
    },
    about: async () => ({ app: "0.1.23", android: "15", model: "Google Pixel 7" }),
  },
}));

const LIMIT = 20_000;
vi.setConfig({ testTimeout: 3 * LIMIT, hookTimeout: LIMIT });

let data: Database;
let root: Root;
const onScreen = () => document.querySelector("#contenu");
const plain = (text: string | null | undefined) => text?.replace(/\s+/g, " ") ?? "";
const text = () => plain(onScreen()?.textContent);
const waitFor = (expected: () => unknown) =>
  vi.waitFor(async () => {
    await act(async () => {});
    await expected();
  }, LIMIT);
const shows = (...texts: string[]) =>
  waitFor(() => {
    for (const one of texts) expect(text()).toContain(one);
  });
const click = (name: string) =>
  act(async () => {
    const found = [...(onScreen()?.querySelectorAll<HTMLElement>("button, a, label") ?? [])].filter(
      (element) => plain(element.getAttribute("aria-label") ?? element.textContent).trim() === name,
    );
    const button = found.at(-1); // that of a dialog comes last
    if (!button) throw new Error(`No « ${name} » in ${text()}`);
    button.click();
  });
const go = (...addresses: string[]) => act(async () => restart("/", ...addresses));
const field = <T extends HTMLElement>(selector: string) => onScreen()?.querySelector(selector) as T;
/** Types in a field as React reads it. */
const type = (selector: "input.input" | "textarea", value: string) =>
  act(async () => {
    const element = field<HTMLInputElement>(selector);
    const of = selector === "textarea" ? HTMLTextAreaElement : HTMLInputElement;
    Object.getOwnPropertyDescriptor(of.prototype, "value")?.set?.call(element, value);
    element.dispatchEvent(new Event("input", { bubbles: true }));
  });
const fillIn = async (title = "Le score disparaît", description = "J'enregistre, puis plus rien.") => {
  await type("input.input", title);
  await type("textarea", description);
};
const typed = () => [field<HTMLInputElement>("input.input").value, field<HTMLTextAreaElement>("textarea").value];
const network = (event: "online" | "offline") => act(async () => void dispatchEvent(new Event(event)));

followAccount();
followReports();
followLinks();

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  phone.posts = [];
  phone.answer = () => ({ status: 204 });
  phone.name = "zz-compte@exemple.fr";
  act(() => phone.changed({ name: "zz-compte@exemple.fr" }));
  localStorage.clear();
  reports.forget();
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, "2026-12-01T08:00:00.000Z");
  storage.data = Promise.resolve(data);
  window.scrollTo = () => {};
  logbook.set(true);
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
  await go("/report");
  await shows("Signaler un bug");
});

afterEach(async () => {
  await act(async () => root.unmount());
  await go();
});

it("sends the report, says so and empties the form", async () => {
  await shows("Ton nom, l’heure et des informations techniques sur l’appli et ton téléphone");
  expect(text()).not.toContain("e-mail");
  await fillIn();
  await click("Envoyer");
  await shows("Merci, ton signalement est envoyé.");
  expect(phone.posts).toMatchObject([
    { title: "Le score disparaît", description: "J'enregistre, puis plus rien.", diagnosis: "", appVersion: "0.1.23" },
  ]);
  expect(typed()).toEqual(["", ""]);
});

it("refuses what the site refuses, with its words", async () => {
  await click("Envoyer");
  await shows("Écris une phrase de 100 caractères au plus.", "Décris le problème en 4000 caractères au plus.");
  expect(phone.posts).toEqual([]);
});

it("no longer says of a field that it was refused once it changes", async () => {
  await click("Envoyer");
  await shows("Écris une phrase");
  await fillIn();
  expect(text()).not.toContain("Écris une phrase");
  expect(text()).not.toContain("Décris le problème en");
});

it("asks to sign in first, and keeps the text", async () => {
  phone.name = undefined;
  await act(async () => phone.changed({}));
  await shows("Il faut un compte", "Ton texte reste là");
  await fillIn();
  // The app may be stopped behind the sign-in page: the text is read again.
  await go();
  await go("/report");
  await shows("Me connecter");
  expect(typed()).toEqual(["Le score disparaît", "J'enregistre, puis plus rien."]);
  await click("Me connecter");
  await shows("Envoyer");
  expect(text()).not.toContain("Il faut un compte");
  expect(typed()).toEqual(["Le score disparaît", "J'enregistre, puis plus rien."]);
  expect(phone.posts).toEqual([]);
});

it("keeps one without a network, and sends it once when the network is back", async () => {
  phone.answer = () => ({ code: "offline" });
  await fillIn();
  await click("Envoyer");
  await shows("Pas de réseau. Ton signalement est gardé", "En attente d’envoi", "Le score disparaît");
  expect(typed()).toEqual(["", ""]);
  await go("/profile");
  await shows("1 signalement en attente d’envoi");

  phone.answer = () => ({ status: 204 });
  await network("online");
  await network("online");
  await waitFor(() => expect(reports.waiting.get()).toEqual([]));
  expect(phone.posts).toHaveLength(2);
  expect(phone.posts[1]?.id).toBe(phone.posts[0]?.id);
  expect(text()).not.toContain("en attente");
});

it("lets the athlete delete one that waits", async () => {
  phone.answer = () => ({ code: "offline" });
  await fillIn();
  await click("Envoyer");
  await shows("En attente d’envoi");
  await click("Supprimer « Le score disparaît »");
  await shows("Supprimer ce signalement ?");
  await click("Supprimer");
  await waitFor(() => expect(text()).not.toContain("En attente d’envoi"));
  phone.answer = () => ({ status: 204 });
  await network("online");
  expect(phone.posts).toHaveLength(1);
});

it.each([
  [{ status: 424 }, "Le signalement n’a pas pu être envoyé. Ton texte est toujours là : réessaie dans un moment."],
  [{ code: "unavailable" }, "Le signalement n’a pas pu être envoyé."],
  [{ status: 429 }, "Tu as envoyé beaucoup de signalements en peu de temps."],
  [{ code: "not-member" }, "Ce compte n’a pas accès à Chalker."],
])("keeps the text and says why after %o", async (answer, said) => {
  phone.answer = () => answer;
  await fillIn();
  await click("Envoyer");
  await shows(said);
  expect(typed()).toEqual(["Le score disparaît", "J'enregistre, puis plus rien."]);
  expect(reports.waiting.get()).toEqual([]);
  // Sent again as it is, it is the same report: the server makes one issue of it.
  await click("Envoyer");
  await waitFor(() => expect(phone.posts).toHaveLength(2));
  expect(phone.posts[1]?.id).toBe(phone.posts[0]?.id);
});

it("adds the diagnosis that it shows, word for word, with nothing of the logbook", async () => {
  // Another logbook, full of made-up years.
  const file = await openFile(nodeSqlite());
  await fill(new Database(file));
  await fillIn();
  expect(onScreen()?.querySelector("pre")).toBeNull();
  await click("Ajouter un diagnostic");
  await click("Voir ce qu’il contient");
  await waitFor(() => expect(onScreen()?.querySelector("pre")).not.toBeNull());
  const shown = onScreen()?.querySelector("pre")?.textContent ?? "";
  await click("Envoyer");
  await shows("Merci, ton signalement est envoyé.");
  expect(phone.posts[0]?.diagnosis).toBe(shown);

  expect(shown.split("\n").map((line) => line.split(" : ")[0])).toEqual([
    "Appli",
    "Android",
    "Téléphone",
    "WebView",
    "Écran",
    "Langue",
    "Fuseau horaire",
    "Base de données",
    "Réseau",
    "Compte Chalker",
    "Sauvegardes",
    "Polar",
    "Withings",
    "Peppy",
    "Rappels",
  ]);
  // Every text, and every number with a comma, that a table of the logbook holds, and the account.
  const tables = await file.query("select name from sqlite_master where type = 'table'", []);
  const held = new Set(["zz-compte", "102,5"]);
  for (const { name } of tables) {
    for (const row of await file.query(`select * from ${String(name)}`, [])) {
      for (const value of Object.values(row)) {
        const said = String(value ?? "");
        if ((typeof value === "string" && said.length >= 6) || /^\d+\.\d+$/.test(said)) held.add(said);
      }
    }
  }
  held.delete("Europe/Paris"); // the zone of the phone, which the diagnosis gives
  expect(held.size).toBeGreaterThan(200);
  expect([...held].filter((one) => shown.includes(one))).toEqual([]);
});

it("opens filled in with the name of a movement, and the text is the athlete's", async () => {
  await go(`/report/${encodeURIComponent("Wall walk 1/2")}`);
  await shows("Signaler un bug");
  expect(typed()).toEqual([
    "Mouvement à ajouter : Wall walk 1/2",
    "Je propose d’ajouter « Wall walk 1/2 » au catalogue de tout le groupe.",
  ]);
  await type("textarea", "Autre chose");
  await click("Envoyer");
  await shows("Merci, ton signalement est envoyé.");
  expect(phone.posts[0]?.description).toBe("Autre chose");
  expect(places.get().at(-1)?.address).toBe("/report/Wall%20walk%201%2F2");
});

it.each(["Pompes 100 %", "100%25 strict", "Clean / jerk", "Développé couché", "Burpee 🔥", "Trou # ? & + .."])(
  "opens filled in with « %s », as it was typed",
  async (name) => {
    // The address is that of the link, as the screens that add a movement make it.
    await go(`/report/${encodeURIComponent(name)}`);
    await shows("Signaler un bug");
    expect(typed()).toEqual([
      `Mouvement à ajouter : ${name}`,
      `Je propose d’ajouter « ${name} » au catalogue de tout le groupe.`,
    ]);
  },
);

it("reads the name from the link that is followed, whatever is in it", async () => {
  const name = "Développé 100 % / 🔥";
  const link = document.createElement("a");
  link.href = `#/report/${encodeURIComponent(name)}`;
  await act(async () => {
    onScreen()?.append(link);
    link.click();
    link.remove();
  });
  await waitFor(() => expect(typed()[0]).toBe(`Mouvement à ajouter : ${name}`));
});
