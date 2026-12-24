// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { back, open, places } from "../../src/navigation";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { achievements } from "../../src/storage/tables";
import * as made from "../comparison/made-up";
import { nodeSqlite } from "../storage/node";

// Marking, correcting and removing a level, and the order of the skillsets, on a real database: MarkSkillTests.cs and
// SkillLevelTests.cs of the site.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));

const TODAY = "2026-12-12";

let data: Database;
let root: Root;

const screen = () => document.querySelector("#contenu") as HTMLElement;
const one = <T extends Element = HTMLElement>(selector: string) => screen().querySelector(selector) as T;
const until = (check: () => void) => act(() => vi.waitFor(check));
const shows = (text: string) => until(() => expect(screen().textContent).toContain(text));
const go = (address: string) => act(async () => open(address));
const title = () => one("h1").textContent;
const saved = () => data.all(achievements);

async function press(element: Element | null | undefined) {
  await act(async () => (element as HTMLElement).click());
}

/** The links are followed by main.tsx, which is not here: what they lead to is opened. */
const follow = (text: string) => go(button(text)?.getAttribute("href")?.slice(1) ?? "");

const button = (text: string) =>
  [...screen().querySelectorAll("button, a")].find((b) => (b.getAttribute("aria-label") ?? b.textContent) === text);

/** What a browser does when the athlete changes a field. */
async function fill(selector: string, value: string) {
  const input = one<HTMLInputElement>(selector);
  const prototype = input instanceof HTMLTextAreaElement ? HTMLTextAreaElement : HTMLInputElement;
  await act(async () => {
    Object.getOwnPropertyDescriptor(prototype.prototype, "value")?.set?.call(input, value);
    input.dispatchEvent(new Event("input", { bubbles: true }));
  });
}

const slide = (position: number) => fill(".lv-range", String(position));
const save = () => press(button("Enregistrer"));

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ now: new Date(`${TODAY}T12:00:00`), toFake: ["Date"] });
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, made.CREATED);
  storage.data = Promise.resolve(data);
  window.scrollTo = () => {};
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
});

afterEach(async () => {
  await act(async () => {
    while (places.get().length > 1) back();
    root.unmount();
  });
  vi.useRealTimers();
});

it("the slider names each position, and a level is saved with today and announced", async () => {
  await go("/skills/ring-row");
  await shows("Disponible");
  expect(one("output").textContent).toBe("Pas encore");
  expect(one<HTMLInputElement>('input[type="date"]').value).toBe(TODAY);

  await slide(2);
  expect(one("output").textContent).toBe("En progrès · 3 reps");
  expect(one(".lv-range").getAttribute("aria-valuetext")).toBe("En progrès · 3 reps");
  await save();

  await shows("Nouveau palier\u00a0: 3 reps\u202f!");
  expect(one("[role=status]").textContent).toContain("Série à réussir");
  expect(await saved()).toMatchObject([{ skillKey: "ring-row", level: 3, achievedOn: TODAY, note: null }]);
  expect(one<HTMLInputElement>(".lv-range").value).toBe("2");

  await slide(5);
  await save();
  await shows("Ring row acquis\u202f!");
  expect(one("[role=status]").textContent).toContain("Nouveau skill disponible\u00a0: Box pull-up.");
  expect(await saved()).toHaveLength(1);

  // The same level again with nothing else keeps its date and note, and says nothing.
  await save();
  await until(() => expect(screen().querySelector("[role=status]")).toBeNull());
  expect(await saved()).toMatchObject([{ level: 10, achievedOn: TODAY }]);
});

it.each([
  ["", "", "Indique la date."],
  ["2999-01-01", "", "La date ne peut pas être dans le futur."],
  [TODAY, "x".repeat(301), "La note ne doit pas dépasser 300 caractères."],
])("a wrong date or note is refused, and shown with the fields open", async (date, note, message) => {
  await go("/skills/ring-row");
  await shows("Disponible");
  await slide(1);
  await fill('input[type="date"]', date);
  await fill("textarea", note);
  await save();

  await until(() => expect(one(".error-msg")?.textContent).toBe(message));
  expect(one<HTMLDetailsElement>("details.mark-more").open).toBe(true);
  expect(document.activeElement?.getAttribute("aria-invalid")).toBe("true");
  expect(await saved()).toEqual([]);
});

it("a locked skill asks once more, names what is missing and leaves it as it is", async () => {
  await go("/skills/ring-muscle-up");
  await shows("Il te manque 2 prérequis.");
  await slide(2);
  await fill("textarea", "Gros kip");
  await save();

  await until(() => expect(title()).toBe("Enregistrer 2 reps sur Ring muscle-up\u202f?"));
  expect([...screen().querySelectorAll(".alert li")].map((li) => li.textContent)).toEqual([
    "Ring dip",
    "Chest-to-bar pull-up",
  ]);
  expect(await saved()).toEqual([]);

  // Back returns to the form, with nothing saved.
  await act(async () => back());
  await until(() => expect(title()).toBe("Ring muscle-up"));

  await slide(2);
  await fill("textarea", "Gros kip");
  await save();
  await press(button("Enregistrer quand même"));
  await shows("Les prérequis n'ont pas été modifiés.");
  expect(await saved()).toMatchObject([{ skillKey: "ring-muscle-up", level: 2, note: "Gros kip" }]);
  // Once started it is no longer locked.
  expect(screen().textContent).not.toContain("Il te manque");
});

it("the date and note are changed, then the level is removed after a question", async () => {
  await go("/skills/ring-row");
  await shows("Disponible");
  await slide(5);
  await save();
  await shows("Ton skill");

  await follow("Modifier");
  await until(() => expect(one<HTMLInputElement>('input[type="date"]')?.value).toBe(TODAY));
  await fill('input[type="date"]', "2026-05-02");
  await fill("textarea", "Après");
  await press(button("Enregistrer les modifications"));
  await shows("Acquis, depuis le 2 mai 2026");
  expect(await saved()).toMatchObject([{ level: 10, achievedOn: "2026-05-02", note: "Après" }]);
  // Back does not return to the form that was sent.
  expect(places.get().map(({ address }) => address)).toEqual(["/", "/skills/ring-row"]);

  // « Not yet » asks the same question as « Retirer ».
  await slide(0);
  await save();
  await until(() => expect(title()).toBe("Effacer ta progression sur Ring row\u202f?"));
  expect(screen().textContent).toContain("Ring row redeviendra «\u00a0Disponible\u00a0».");
  expect(screen().textContent).toContain("Les skills qui en dépendent");
  expect(await saved()).toHaveLength(1);
  await act(async () => back());
  await until(() => expect(one<HTMLInputElement>(".lv-range").value).toBe("5"));

  await follow("Retirer");
  await until(() => expect(title()).toBe("Effacer ta progression sur Ring row\u202f?"));
  await press(button("Retirer"));
  await until(() => expect(title()).toBe("Ring row"));
  expect(await saved()).toEqual([]);
  expect(places.get().map(({ address }) => address)).toEqual(["/", "/skills/ring-row"]);
});

it("a level that cannot be written leaves the form as it was typed, and says so", async () => {
  await go("/skills/ring-row");
  await shows("Disponible");
  await slide(2);
  await fill("textarea", "Enfin");
  const write = vi.spyOn(data, "write").mockRejectedValueOnce(new Error("disk full"));
  await save();

  await until(() => expect(one('[role="alert"]')).not.toBeNull());
  expect(one<HTMLTextAreaElement>("textarea").value).toBe("Enfin");
  expect(one<HTMLInputElement>(".lv-range").value).toBe("2");

  await save();
  await shows("Nouveau palier");
  expect(screen().querySelector('[role="alert"]')).toBeNull();
  write.mockRestore();
});

it("the page that changes or removes a level that is not there says so", async () => {
  await go("/skills/ring-row/edit");
  await shows("Rien à afficher");
  await go("/skills/ring-row/remove");
  await shows("Rien à afficher");
});

it("the skillsets move one place at a time, and their order is kept", async () => {
  const names = () => [...screen().querySelectorAll(".row-main")].map((row) => row.textContent);
  await go("/skills");
  await until(() => expect(button("Réordonner les skillsets")).toBeDefined());
  await follow("Réordonner les skillsets");
  await until(() => expect(names()).toHaveLength(7));
  const [first, second] = names();
  const up = button(`Monter ${second}`) as HTMLElement;
  expect(button(`Monter ${first}`)?.getAttribute("aria-disabled")).toBe("true");

  up.focus();
  await press(up);
  await until(() => expect(names().slice(0, 2)).toEqual([second, first]));
  expect(document.activeElement).toBe(button(`Monter ${second}`));
  expect((await data.athlete()).skillsetOrder?.slice(0, 2)).toEqual(["pushing", "pulling"]);
});
