// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { back, open, places } from "../../src/navigation";
import type { Session } from "../../src/rules/session";
import { allMarks, readSessions } from "../../src/screens/sessions/readSessions";
import { Database, remove } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { sessions } from "../../src/storage/tables";
import { fillYears } from "../data/years";
import { nodeSqlite } from "../storage/node";

// The list and the page of a session, on a real database. What needs a real layout, the calendar that follows the list
// above all, is in e2e/sessions.spec.ts.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));

const TODAY = "2026-12-24";

let data: Database;
let root: Root;

const onScreen = () => document.querySelector("#contenu");
const words = () => onScreen()?.textContent ?? "";
const shows = (text: string) => act(() => vi.waitFor(() => expect(words()).toContain(text)));
const go = (address: string) => act(async () => open(address));
const press = (selector: string) => act(async () => onScreen()?.querySelector<HTMLElement>(selector)?.click());
const first = async (where: string) => (await data.all(sessions, where))[0] as Session;

async function start(years: number) {
  data = new Database(await openFile(nodeSqlite()));
  if (years > 0) await fillYears(data, { today: TODAY, years });
  else await data.addSeed(catalogues.movements, catalogues.aliases, "2026-01-05T08:00:00.000Z");
  storage.data = Promise.resolve(data);
  await act(async () => root.render(<App />));
}

beforeEach(() => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ now: new Date(`${TODAY}T11:00:00Z`), toFake: ["Date"] });
  window.scrollTo = () => {};
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
});

afterEach(async () => {
  await act(async () => {
    while (places.get().length > 1) back();
    root.unmount();
  });
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

it("without a session, the list says what it will show", async () => {
  await start(0);
  await go("/sessions");
  await shows("Aucune séance pour l'instant");
  expect(onScreen()?.querySelector(".cal")).toBeNull();
  newSession(".empty");
});

it("« Nouvelle séance » is under the list", async () => {
  await start(1);
  await go("/sessions");
  await shows("Aujourd'hui · jeu. 24 déc.");
  newSession(".actionbar");
});

/** The only main button: a tap on it is in e2e/entry.spec.ts. */
function newSession(within: string) {
  const buttons = [...(onScreen()?.querySelectorAll(".btn-primary") ?? [])];
  const shown = buttons.map((b) => [b.textContent, b.getAttribute("href"), b.closest(within) !== null]);
  expect(shown).toEqual([["Nouvelle séance", "#/sessions/choose", true]]);
}

it("the list reads the sessions it shows and no other, in the order of the calendar", async () => {
  await start(1);
  const whole = vi.spyOn(sessions, "read");
  const { all, cards } = await readSessions(data, TODAY, 0, 0);
  expect(cards).toHaveLength(20);
  const more = await readSessions(data, TODAY, 0, 40);
  expect(more.cards).toHaveLength(40);
  // The first ones are not read nor worked out again, so that their cards are not drawn again.
  expect(more.cards.slice(0, 20).every(({ row }, at) => row !== undefined && row === cards[at]?.row)).toBe(true);
  const read = await Promise.all(whole.mock.results.map(({ value }) => value as Promise<readonly Session[]>));
  expect(read.map((of) => of.length)).toEqual([20, 20]);
  whole.mockRestore();

  const every = await data.all(sessions);
  expect(all.map(({ id }) => id)).toEqual(every.map(({ id }) => id));
  const has = (s: Session, ...types: string[]) => s.parts.some(({ type }) => types.includes(type));
  expect(await allMarks(data)).toEqual(
    every.map((s) => ({
      id: s.id,
      performedOn: s.performedOn,
      performedAt: s.performedAt,
      planned: s.isPlanned,
      wod: has(s, "amrap", "for_time", "emom"),
      strength: has(s, "strength"),
      renfo: has(s, "accessory"),
    })),
  );
});

it("the list goes to an old day without the sessions before it, and never cuts a day", async () => {
  await start(2);
  const all = await allMarks(data);
  const second = all.findIndex(({ performedOn }, at) => all[at - 1]?.performedOn === performedOn);
  expect(second).toBeGreaterThan(0);
  const whole = vi.spyOn(sessions, "read");
  for (const [at, first] of [
    [200, 200],
    [second, second - 1],
  ] as const) {
    const { from, cards } = await readSessions(data, TODAY, at, at + 20);
    expect(from).toBe(first);
    expect(cards.map(({ id }) => id)).toEqual(all.slice(first, at + 20).map(({ id }) => id));
  }
  const read = await Promise.all(whole.mock.results.map(({ value }) => value as Promise<readonly Session[]>));
  expect(read.map((of) => of.length)).toEqual([20, 21]);
  whole.mockRestore();
  // Past the end, once sessions were deleted, the last ones are left.
  expect((await readSessions(data, TODAY, all.length + 5, all.length + 25)).cards.at(-1)?.id).toBe(all.at(-1)?.id);
});

it("the list follows the data", async () => {
  await start(1);
  await go("/sessions");
  await shows("Aujourd'hui · jeu. 24 déc.");
  const yesterday = await first("performed_on = '2026-12-23'");
  await act(() => data.write(remove(sessions, yesterday.id)));
  await act(() => vi.waitFor(() => expect(words()).not.toContain("Mercredi 23 déc.")));
});

it("the page of a done session has its three parts", async () => {
  await start(2); // the watch comes with the second year
  const done = await first(
    `is_planned = 0 and notes is not null and rpe is not null
     and id in (select session_id from session_parts where type = 'strength')
     and id in (select session_id from workouts)`,
  );
  await go(`/sessions/${done.id}`);
  await shows(done.notes ?? "");
  expect(onScreen()?.querySelector(".lift-head .lift-name")).not.toBeNull();
  await press('a[href="#effort"]');
  await shows(`RPE ${done.rpe}`);
  expect(words()).toContain("Temps par zone");
  expect(words()).not.toContain(done.notes);
  await press('a[href="#corps"]');
  await shows("Muscles sollicités");
  // What M53 and M54 bring is not there.
  expect(words()).not.toMatch(/Modifier|Supprimer|benchmark/);
});

it("a plan has neither tabs nor a text to share", async () => {
  await start(1);
  const plan = await first("is_planned = 1");
  await go(`/sessions/${plan.id}`);
  await shows("Planifiée");
  expect(onScreen()?.querySelector(".anchor-bar, .session-head button")).toBeNull();
});

it("a session that is no longer there says so", async () => {
  await start(1);
  const done = await first("is_planned = 0");
  await go(`/sessions/${done.id}`);
  await act(() => vi.waitFor(() => expect(onScreen()?.querySelector(".anchor-bar")).not.toBeNull()));
  await act(() => data.write(remove(sessions, done.id)));
  await shows("Rien à afficher");
});

it("a session is copied as text, or shown selected when the phone refuses", async () => {
  await start(1);
  const done = await first("is_planned = 0");
  await go(`/sessions/${done.id}`);
  await act(() => vi.waitFor(() => expect(onScreen()?.querySelector(".session-head button")).not.toBeNull()));
  const copied: string[] = [];
  vi.stubGlobal("navigator", { clipboard: { writeText: async (text: string) => void copied.push(text) } });
  await press(".session-head button");
  await shows("Séance copiée");
  expect(copied[0]).toContain(`${onScreen()?.querySelector("h1")?.textContent}`);

  vi.stubGlobal("navigator", {});
  await press(".session-head button");
  await shows("La copie n'a pas marché");
  expect(document.activeElement).toBe(onScreen()?.querySelector("textarea"));
  expect(onScreen()?.querySelector("textarea")?.value).toBe(copied[0]);
  expect(words()).not.toContain("Séance copiée");
});
