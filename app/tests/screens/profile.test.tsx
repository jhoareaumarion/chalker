// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { back, open, places } from "../../src/navigation";
import type { BodyWeight } from "../../src/rules/body-weight";
import { Decimal } from "../../src/rules/decimal";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { bodyWeights } from "../../src/storage/tables";
import { weight } from "../storage/made-up";
import { nodeSqlite } from "../storage/node";

// Profil and its pages, on a real database: what each one writes, and that the pages that depend on it follow.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));

/** For a slow machine. */
const LIMIT = 20_000;
vi.setConfig({ testTimeout: 3 * LIMIT, hookTimeout: LIMIT });

let data: Database;
let root: Root;

const onScreen = () => document.querySelector("#contenu");
/** The texts of the site keep their words together with spaces of their own. */
const plain = (text: string | null | undefined) => text?.replace(/\s+/g, " ") ?? "";
const shows = (text: string) =>
  act(() => vi.waitFor(() => expect(plain(onScreen()?.textContent)).toContain(plain(text)), LIMIT));
const go = (address: string) => act(async () => open(address));
const click = (text: string) =>
  act(async () => {
    const found = [...(onScreen()?.querySelectorAll<HTMLElement>("button, a, label") ?? [])].find(
      (element) => plain(element.textContent).trim() === plain(text),
    );
    if (!found) throw new Error(`Nothing on screen says ${text}`);
    found.click();
  });
/** Turns the wheel by one value with the keyboard. */
const turn = (key: "ArrowUp" | "ArrowDown") =>
  act(async () => {
    onScreen()
      ?.querySelector("[role=spinbutton]")
      ?.dispatchEvent(new KeyboardEvent("keydown", { key, bubbles: true }));
  });

const received: BodyWeight = {
  ...weight,
  id: "00000000-0000-4000-8000-000000000001",
  source: "withings",
  sourceAt: "2026-12-20T06:00:00.000Z",
  weightKg: Decimal.of("80.25"),
  fatMassKg: Decimal.of("14.5"),
  muscleMassKg: Decimal.of("35"),
  measuredOn: "2026-12-20",
  measuredAt: "07:00:00",
};

const stored = async () =>
  (await data.all(bodyWeights)).map((w) => [w.measuredOn, w.weightKg?.toString() ?? null, w.source]);

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.setSystemTime(new Date(2026, 11, 24, 12));
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, "2026-12-01T08:00:00.000Z");
  storage.data = Promise.resolve(data);
  window.scrollTo = () => {};
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
  await go("/profile");
});

afterEach(async () => {
  vi.useRealTimers();
  await act(async () => {
    while (places.get().length > 1) back();
    root.unmount();
  });
});

it("each setting is saved, said on Profil, and shown on its row", async () => {
  await shows("Compte à rebours 3 s · barre 20 kg · repos 2 min");

  await go("/profile/run");
  await shows("Poids de ma barre");
  await click("15 kg");
  await click("Enregistrer");
  await shows("Réglages de séance enregistrés.");
  await shows("barre 15 kg");

  await go("/profile/standards");
  await shows("Hauteur de box (cm)");
  await click("75");
  await click("Enregistrer");
  await shows("Box 75 cm · haltère 12,5 kg · kettlebell 12 kg");

  await go("/profile/target");
  await shows("Séances par semaine");
  await click("4");
  await click("Enregistrer");
  await shows("Objectif enregistré.");
  await shows("4 / semaine");

  await click("Femme");
  await shows("Choix enregistré.");
  expect(await data.athlete()).toMatchObject({ barKg: 15, weeklyTarget: 4, sex: "women" });

  await go("/profile/height");
  await shows("Taille");
  await turn("ArrowUp");
  await click("Enregistrer");
  await shows("Taille enregistrée.");
  await shows("171 cm");
  await go("/profile/height");
  await shows("Retirer ma taille");
  await click("Retirer ma taille");
  await shows("Taille retirée.");
  expect((await data.athlete()).heightCm).toBeNull();
});

it("one weight a day: typed, corrected, replaced and deleted as on the site", async () => {
  await shows("À renseigner");
  await go("/profile/weight");
  await shows("Ajouter un poids");
  expect(onScreen()?.querySelector('[aria-label="Partir de"]')).not.toBeNull();
  await click("80,0");
  await turn("ArrowDown");
  await click("Enregistrer");
  await shows("Poids enregistré : 79,9 kg.");
  await shows("Dernier poids : 79,9 kg, le 24 déc. 2026");

  // Links are followed by main.tsx, not by the frame: each address is opened.
  await go("/profile/weight/new");
  await shows("Date");
  await turn("ArrowUp");
  await click("Enregistrer");
  await shows("Poids enregistré : 80 kg. Il remplace celui que tu avais saisi pour ce jour (79,9 kg).");
  expect(await stored()).toEqual([["2026-12-24", "80", null]]);

  const [only] = await data.all(bodyWeights);
  await go(`/profile/weight/${only?.id}/edit`);
  await shows("Supprimer ce poids");
  await go(`/profile/weight/${only?.id}/delete`);
  await shows("La suppression est définitive.");
  await click("Supprimer");
  // No weight is left: back to Profil.
  await shows("Poids supprimé.");
  await shows("À renseigner");
  expect(await stored()).toEqual([]);
});

it("a received weigh-in is not corrected, and keeps its row once deleted", async () => {
  await act(() => data.write(save(bodyWeights, received)));
  await shows("80,25 kg · 20 déc. 2026 · Withings");
  await shows("Masse grasse 14,5 kg · masse musculaire 35 kg");

  await go("/profile/composition");
  await shows("14,5 kg · 18 % du poids");

  await go(`/profile/weight/${received.id}/edit`);
  await shows("Rien à afficher");

  await go("/profile/weight");
  await shows("Une pesée Withings se corrige chez Withings");
  await go(`/profile/weight/${received.id}/delete`);
  await shows("Elle n'est pas supprimée chez Withings.");
  await click("Supprimer");
  await shows("Poids supprimé.");
  expect(await stored()).toEqual([["2026-12-20", null, "withings"]]);
});

it("the weight beside the records is shown or hidden as soon as it is chosen", async () => {
  await act(() => data.write(save(bodyWeights, received)));
  await go("/profile/weight");
  await shows("Ton poids avec tes PR");
  await click("Masquer");
  await act(() => vi.waitFor(async () => expect((await data.athlete()).showsWeightWithPrs).toBe(false), LIMIT));
});

it("a write that fails leaves the form as it was chosen, and says so", async () => {
  await go("/profile/target");
  await shows("Séances par semaine");
  await click("4");
  const write = vi.spyOn(data, "write").mockRejectedValueOnce(new Error("disk full"));
  await click("Enregistrer");
  await shows("Erreur inattendue");
  expect(onScreen()?.querySelector<HTMLInputElement>("input:checked")?.value).toBe("4");
  write.mockRestore();
  await click("Enregistrer");
  await shows("Objectif enregistré.");
});

it("the privacy page opens in the browser, signed in or not, and without a network the app says so", async () => {
  // Signed out: nobody is in these tests.
  const row = () =>
    [...(onScreen()?.querySelectorAll("a") ?? [])].find((a) => a.textContent?.includes("Confidentialité"));
  await shows("Confidentialité");
  expect(row()?.getAttribute("href")).toBe("https://chalker.hoareau-marion.eu/privacy");

  let followed = false;
  const follows = (event: Event) => {
    followed = !event.defaultPrevented;
    event.preventDefault();
  };
  document.addEventListener("click", follows);
  const online = vi.spyOn(navigator, "onLine", "get").mockReturnValue(false);
  await act(async () => row()?.click());
  expect(followed).toBe(false);
  expect(onScreen()?.querySelector("[role=alert]")?.textContent).toContain("Pas de réseau");

  online.mockReturnValue(true);
  await act(async () => row()?.click());
  expect(followed).toBe(true);
  expect(onScreen()?.querySelector("[role=alert]")).toBeNull();
  document.removeEventListener("click", follows);
  online.mockRestore();
});
