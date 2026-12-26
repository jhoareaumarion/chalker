// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { back, followLinks, open, places } from "../../src/navigation";
import { addDays } from "../../src/rules/days";
import type { Night } from "../../src/rules/night";
import { readTrends } from "../../src/screens/trends/readTrends";
import { type Change, Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes, nights, sessions } from "../../src/storage/tables";
import { session } from "../comparison/made-up";
import { night } from "../rules/watch-data";
import { nodeSqlite } from "../storage/node";

// « Tendances » in the app, on a real database: without a watch and with one, and what a reading brings.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));
// The times shown are those of the zone, wherever the tests run.
vi.mock("../../src/clock", async (original) => ({
  ...(await original<typeof import("../../src/clock")>()),
  timeZone: () => "Europe/Paris",
}));

const TODAY = "2026-12-24";

let data: Database;
let root: Root;

const page = () => document.querySelector("#contenu") as HTMLElement;
const words = () => (page().textContent ?? "").replaceAll(/[\u00a0\u202f]/g, " ");
const shows = (text: string) => act(() => vi.waitFor(() => expect(words()).toContain(text), 4_000));
const go = (address: string) => act(async () => open(address));
const headings = () => [...page().querySelectorAll("h2 .part-kind")].map((h) => h.textContent);
const links = () => [...page().querySelectorAll(".anchor-bar a")].map((a) => a.textContent);

followLinks();

/** 45 minutes of strength rated 8, so a load of 360, so many days ago. */
const done = (daysAgo: number, rpe: number | null = 8) =>
  session(addDays(TODAY, -daysAgo), [], {
    rpe,
    durationSeconds: 2700,
    durationSource: "typed",
  });

/** The night of so many days before today, not of the day of `watch-data`. */
const slept = (daysAgo: number, more: Partial<Night> = {}) => {
  const wakeDate = addDays(TODAY, -daysAgo);
  const startsAt = `${addDays(wakeDate, -1)}T22:00:00.000Z`;
  return { ...night(daysAgo), wakeDate, startsAt, endsAt: `${wakeDate}T06:00:00.000Z`, ...more };
};

const write = (...changes: Change[]) => act(() => data.write(...changes));

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ toFake: ["Date"], now: new Date(`${TODAY}T11:00:00Z`) });
  window.scrollTo = () => {};
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, "2026-01-05T08:00:00.000Z");
  storage.data = Promise.resolve(data);
  expect(await data.all(athletes)).toHaveLength(0);
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  await act(async () => root.render(<App />));
});

afterEach(async () => {
  await act(async () => root.unmount());
  while (places.get().length > 1) back();
  vi.useRealTimers();
});

it("shows the load alone without a watch, and what a reading then brings without leaving the page", async () => {
  await write(...[0, 1, 8, 15, 22, 29, 40].map((ago) => save(sessions, done(ago))), save(sessions, done(2, null)));
  await go("/trends");
  await shows("Charge sur 7 jours");
  expect(headings()).toEqual(["Charge sur 7 jours"]);
  expect(links()).toEqual([]);
  expect(words()).toContain("7 derniers jours, du ven. 18 au jeu. 24 déc.");
  expect(words()).toContain("Charge720 UA");
  expect(words()).toContain("+100 % par rapport aux 4 semaines d’avant (360 UA en moyenne).");
  expect(words()).toContain("1 séance des 7 derniers jours sans charge (sans RPE ou sans durée).");
  expect(words()).not.toMatch(/Polar|Dose|Nuits|Sommeil/);

  await write(...Array.from({ length: 63 }, (_, ago) => save(nights, slept(ago))));
  await shows("Sommeil");
  expect(headings()).toEqual(["Charge sur 7 jours", "Nuits", "Sommeil"]);
  expect(links()).toEqual(["Charge", "Nuits", "Sommeil"]);
  expect([...page().querySelectorAll(".data-source")].map((p) => p.textContent)).toEqual(["Polar", "Polar", "Polar"]);
  expect(words()).toContain("VFC de nuit");
  expect(words()).toContain("La semaine dernière, du lun. 14 au dim. 20 déc.");
  expect(words()).toContain("Durée moyenne7h30Coucher± 0 minautour de 23:00");
  expect([...page().querySelectorAll(".tr-weeks dt")].map((d) => d.textContent)).toHaveLength(4);
  expect(page().querySelectorAll("svg.load-chart")).toHaveLength(2);
});

it("says that there is nothing yet", async () => {
  await go("/trends");
  await shows("Aucune séance avec une charge sur ces 56 jours.");
  expect(words()).toContain("Pas encore 4 semaines avant ces 7 jours pour comparer.");
  expect(page().querySelector("svg.load-chart")).toBeNull();
});

it("opens on the section that a tile of « Forme » names", async () => {
  const reached: string[] = [];
  Element.prototype.scrollIntoView = function () {
    reached.push(this.id);
  };
  await write(...Array.from({ length: 63 }, (_, ago) => save(nights, slept(ago))));
  await go("/trends/sommeil");
  await shows("Les 4 dernières semaines");
  await act(() => vi.waitFor(() => expect(reached).toEqual(["sommeil"])));
});

it("reads the period of the charts, and the first session ever for the mean", async () => {
  await write(save(sessions, done(400)), save(sessions, done(0)));
  const read = await readTrends(data, TODAY, "Europe/Paris");
  expect(read.load.mean).toBe(0);
  expect(read.load.blocks.map((block) => block.load)).toEqual([0, 0, 0, 0, 0, 0, 0, 360]);
});
