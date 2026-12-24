// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { back, followLinks, open, places } from "../../src/navigation";
import type { ForTimePart, Session } from "../../src/rules/session";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes, sessions } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";

// The pages of a benchmark on a real database: a version is started and saved, compared, listed, marked and unmarked.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));

let data: Database;
let root: Root;

const page = () => document.querySelector("#contenu") as HTMLElement;
const all = (selector: string) => [...page().querySelectorAll<HTMLElement>(selector)];
const textOf = (element: Element | null | undefined) =>
  element?.textContent
    ?.replaceAll(/[\u00a0\u202f]/g, " ")
    .replaceAll("’", "'")
    .trim() ?? "";
const words = () => textOf(page());
const title = () => textOf(page().querySelector("h1"));
const shows = (text: string) => act(() => vi.waitFor(() => expect(words()).toContain(text), 4_000));
const titled = (text: string) => act(() => vi.waitFor(() => expect(title()).toBe(text), 4_000));
const go = (address: string) => act(async () => open(address));

// What main.tsx does beside App.
followLinks();

async function click(element: HTMLElement | undefined, name: string) {
  if (!element) throw new Error(`« ${name} » is not on « ${title()} »: ${words()}`);
  await act(async () => element.click());
}
const press = (name: string) =>
  click(
    all("button, a.btn").find((b) => textOf(b) === name),
    name,
  );
/** A radio or a segment, by the start of its label. */
const choose = (name: string) => {
  const label = all("label").find((l) => textOf(l).startsWith(name)) as HTMLLabelElement | undefined;
  return click(label?.control ?? undefined, name);
};
async function type(input: HTMLInputElement | null | undefined, value: string) {
  if (!input) throw new Error(`No field on « ${title()} »: ${words()}`);
  const own = Object.getOwnPropertyDescriptor(Object.getPrototypeOf(input), "value");
  await act(async () => {
    own?.set?.call(input, value);
    input.dispatchEvent(new Event("input", { bubbles: true }));
  });
}

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ toFake: ["Date"], now: new Date("2026-12-24T17:30:00Z") });
  window.scrollTo = () => {};
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, "2026-01-05T08:00:00.000Z");
  storage.data = Promise.resolve(data);
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
});

afterEach(async () => {
  // Unmounted first: a page that takes « back » for itself would never leave.
  await act(async () => root.unmount());
  while (places.get().length > 1) back();
  vi.useRealTimers();
});

/** Fran Rx, from the catalogue to its saved session, done in a time typed as `digits`. */
async function fran(digits: string) {
  await go("/sessions/benchmarks/fran");
  await shows("Pas encore fait");
  if (words().includes("Sert à choisir")) await choose("Homme");
  await press("Continuer");
  await titled("Date et score");
  expect(textOf(page().querySelector(".eyebrow"))).toBe("Benchmark · Fran · Rx");
  await type(page().querySelector<HTMLInputElement>("input.input-time"), digits);
  await press("Continuer");
  await press("Passer");
  await titled("Ta séance");
  await press("Enregistrer la séance");
  await shows("Comparaison");
}

it("the catalogue is filtered, and a version asks « Homme » or « Femme » once", async () => {
  await go("/sessions/benchmarks");
  await shows("21-15-9 Thruster, Pull-up · cap 12 min");
  const filter = page().querySelector<HTMLInputElement>("input[type=search]");
  await type(filter, "zzz");
  expect(words()).toContain("Aucun benchmark trouvé");
  await type(filter, "fran");
  expect(words()).toContain("1 benchmark sur");
  await press("Effacer le filtre");
  expect(words()).toContain("Cindy");

  await go("/sessions/benchmarks/fran");
  await shows("For Time · cap 12 min");
  await press("Continuer");
  expect(words()).toContain("Choisis Homme ou Femme pour remplir les charges.");
  await choose("Femme");
  expect(words()).toContain("Thruster 29 kg");
  await press("Continuer");
  await titled("Date et score");
  expect((await data.all(athletes))[0]?.sex).toBe("women");
});

it("a benchmark done twice is compared, listed with its best, unmarked and marked again", async () => {
  await fran("510");
  expect(words()).toContain("Ton premier Fran · Rx. Rien à comparer pour l'instant.");
  const [first] = await data.all(sessions);
  expect(first?.parts[0]).toMatchObject({ benchmarkKey: "fran", benchmarkVersion: "rx", times: 1, blockRounds: null });
  expect((first as Session).parts[0] as ForTimePart).toHaveProperty("timeSeconds", 310);

  // The time of day of a session orders the tries of one day.
  vi.setSystemTime(new Date("2026-12-24T18:30:00Z"));
  await fran("431");
  expect(words()).toContain("Mieux que la dernière fois, et ton meilleur Fran · Rx.");
  await press("Précédents résultats");
  await shows("Précédents résultats, toutes versions.");
  await act(() => vi.waitFor(() => expect(all(".session-fold")).toHaveLength(2)));
  expect(all(".session-fold .tag-pr").map(textOf)).toEqual(["Meilleur"]);
  await act(async () => back());

  await press("Ce n'est pas un benchmark");
  await act(() => vi.waitFor(() => expect(words()).not.toContain("Comparaison")));
  await press("C'est un benchmark");
  await titled("Quel benchmark ?");
  await press("Marquer");
  expect(words()).toContain("Choisis un benchmark.");
  await choose("Scaled");
  await choose("Fran");
  await press("Marquer");
  await shows("Partie marquée Fran · Scaled");
  const marks = (await data.all(sessions)).map((s) => s.parts[0]?.benchmarkVersion);
  expect(marks.sort()).toEqual(["rx", "scaled"]);
});

it("a choice that cannot be written is said, not lost without a word", async () => {
  await go("/sessions/benchmarks/fran");
  await shows("Pas encore fait");
  await choose("Femme");
  vi.spyOn(data, "write").mockRejectedValueOnce(new Error("disk full"));
  await press("Continuer");
  await shows("Erreur inattendue");
});

it("what is changed of an attempt is told on its card, while it is entered and corrected", async () => {
  const card = () => textOf(all("ol .card, section.card").at(0));
  const openCard = () =>
    click(all("ol .card a, ol .card button, section.card [aria-label^='Modifier']")[0], "the card");
  const noCap = async () => {
    await titled("Quel time cap ?");
    await press("Pas de time cap");
    await press("Continuer");
  };
  await go("/sessions/benchmarks/fran");
  await shows("Pas encore fait");
  await choose("Homme");
  await press("Continuer");
  await titled("Date et score");
  await type(page().querySelector<HTMLInputElement>("input.input-time"), "510");
  await press("Continuer");
  await press("Passer");
  await titled("Ta séance");
  expect(card()).not.toContain("modifié");

  await openCard();
  await noCap();
  await titled("Ta séance");
  expect(card()).toContain("modifié Le time cap.");

  await press("Enregistrer la séance");
  await shows("Comparaison");
  const [saved] = await data.all(sessions);
  await go(`/sessions/${saved?.id}/edit`);
  await shows("Modification en cours");
  // Saved as it is, and read again: still said.
  expect(card()).toContain("modifié Le time cap.");

  await openCard();
  await titled("Fran · Rx");
  await click(
    all("button").find((b) => b.getAttribute("aria-label") === "Retirer Pull-up"),
    "Retirer Pull-up",
  );
  await press("OK");
  await shows("Le time cap. Un mouvement retiré : Pull-up.");
  // Reshaped here: its head says « modifié », once.
  expect(card().match(/modifié/g)).toHaveLength(1);
  // The page of the session says the same once it is saved.
  await press("Enregistrer");
  await shows("Le time cap. Un mouvement retiré : Pull-up.");
});
