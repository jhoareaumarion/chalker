// @vitest-environment happy-dom
import { act, useState } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { useToday } from "../../src/clock";
import { allMovements } from "../../src/data/shared";
import { useData } from "../../src/data/useData";
import { back, open, places } from "../../src/navigation";
import type { Page } from "../../src/page";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { bodyWeights } from "../../src/storage/tables";
import { weight } from "../storage/made-up";
import { nodeSqlite } from "../storage/node";

// The frame of the app with pages made for the test, on a real database.

const pages = vi.hoisted((): { current: Page[] } => ({ current: [] }));
vi.mock("../../src/pages", () => ({
  pageAt: (address: string) => {
    const page = pages.current.find((p) => p.address === address);
    return page ? { ...page, slots: {} } : null;
  },
}));

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));

let data: Database;
let root: Root;

const Home = () => <Weights name="home" />;
const Other = () => <Weights name="other" />;

const late: Record<string, () => void> = {};
const readSlowly = (_: Database, name: string) =>
  new Promise<string>((done) => {
    late[name] = () => done(name);
  });
let choose: (name: string) => void;

function Slow() {
  const [name, setName] = useState("a");
  choose = setName;
  const title = useData(readSlowly, name);
  return title && <h1>{title}</h1>;
}

/** What the readers were given, in order. */
let read: string[];
/** What a reader does between its two queries. */
let between: () => Promise<unknown> | undefined;

async function readWeights(from: Database, name: string) {
  read.push(name);
  const first = (await from.all(bodyWeights)).length;
  await between();
  return `${first}-${(await from.all(bodyWeights)).length}`;
}

function Weights({ name }: { name: string }) {
  const count = useData(readWeights, name);
  return <h1>{`${name} ${count ?? "reads"}`}</h1>;
}

function Today() {
  return <h1>{useToday()}</h1>;
}

/** For a slow machine: a few milliseconds are enough. */
const LIMIT = 20_000;
vi.setConfig({ testTimeout: 2 * LIMIT, hookTimeout: LIMIT });

const onScreen = () => document.querySelector("#contenu")?.textContent;
const shows = (text: string) => act(() => vi.waitFor(() => expect(onScreen()).toBe(text), LIMIT));
/** Long enough for a reading that should not be. */
const settle = () => act(() => new Promise((done) => setTimeout(done, 20)));
const weigh = (day: string) => data.write(save(bodyWeights, { ...weight, id: day, measuredOn: day }));

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  read = [];
  between = () => undefined;
  data = new Database(await openFile(nodeSqlite()));
  storage.data = Promise.resolve(data);
  pages.current = [
    { address: "/", Content: Home },
    { address: "/other", Content: Other },
    { address: "/slow", Content: Slow },
    { address: "/today", Content: Today },
  ];
  window.scrollTo = () => {};
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
});

afterEach(async () => {
  vi.useRealTimers();
  await act(async () => {
    while (places.get().length > 1) back();
    root.unmount();
  });
});

it("a page shows a change that is made while it is on screen, and never an empty page again", async () => {
  await shows("home 0-0");
  const seen = new Set<string | null | undefined>();
  const observer = new MutationObserver(() => seen.add(onScreen()));
  observer.observe(document.body, { subtree: true, childList: true, characterData: true });
  await act(() => weigh("2026-12-01"));
  await shows("home 1-1");
  observer.disconnect();
  expect([...seen]).toEqual(["home 1-1"]);
});

it("a page under another one reads nothing, and is right when back returns to it", async () => {
  await shows("home 0-0");
  await act(async () => open("/other"));
  await shows("other 0-0");
  read = [];
  await act(() => weigh("2026-12-01"));
  await shows("other 1-1");
  expect(read).toEqual(["other"]);
  await act(async () => back());
  await shows("home 1-1");
  expect(read).toEqual(["other", "home"]);
});

it("a page that nothing changed is not read again when back returns to it", async () => {
  await shows("home 0-0");
  await act(async () => open("/other"));
  await shows("other 0-0");
  await act(async () => back());
  await settle();
  expect(read).toEqual(["home", "other"]);
});

it("a change between two queries of a reader is never shown half", async () => {
  await shows("home 0-0");
  let changed = false;
  between = async () => {
    if (changed) return;
    changed = true;
    await weigh("2026-12-02");
  };
  const seen: (string | null | undefined)[] = [];
  const observer = new MutationObserver(() => seen.push(onScreen()));
  observer.observe(document.body, { subtree: true, childList: true, characterData: true });
  await act(() => weigh("2026-12-01"));
  await shows("home 2-2");
  await settle();
  observer.disconnect();
  expect(seen).toEqual(["home 2-2"]);
});

it("an old answer never takes the place of a newer one", async () => {
  await act(async () => open("/slow"));
  await act(async () => choose("b"));
  await act(async () => late.b?.());
  await act(async () => late.a?.());
  await settle();
  expect(onScreen()).toBe("b");
});

it("an error of a reader takes the place of its page alone, and can be tried again", async () => {
  const silent = vi.spyOn(console, "error").mockImplementation(() => {});
  between = () => Promise.reject(new Error("broken"));
  await act(async () => open("/other"));
  await act(() => vi.waitFor(() => expect(onScreen()).toContain("Erreur inattendue"), LIMIT));
  expect(document.querySelectorAll("nav a").length).toBeGreaterThan(0);
  between = () => undefined;
  await act(async () => document.querySelector<HTMLElement>("#contenu button")?.click());
  await shows("other 0-0");
  silent.mockRestore();
});

it("the title that comes with the data takes the focus", async () => {
  await act(async () => open("/slow"));
  await act(async () => late.a?.());
  await shows("a");
  await settle();
  expect(document.activeElement?.textContent).toBe("a");
});

it("what is shared is read once by several readers, and again after a change", async () => {
  const movements = await allMovements(data);
  expect(await allMovements(data)).toBe(movements);
  await act(() => weigh("2026-12-01"));
  expect(await allMovements(data)).not.toBe(movements);
});

it("midnight passes with the app open", async () => {
  vi.useFakeTimers({ now: new Date(2026, 11, 24, 23, 59, 58) });
  await act(async () => open("/today"));
  expect(onScreen()).toBe("2026-12-24");
  await act(() => vi.advanceTimersByTimeAsync(3000));
  expect(onScreen()).toBe("2026-12-25");
  // Asleep for two days: no timer rang.
  vi.setSystemTime(new Date(2026, 11, 27, 8));
  await act(async () => document.dispatchEvent(new Event("visibilitychange")));
  expect(onScreen()).toBe("2026-12-27");
});
