// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { catalogues } from "../../src/catalogues";
import { back, open, places } from "../../src/navigation";
import { sessionCreate } from "../../src/rules/session-rules";
import { type Workout, workoutReceive, workoutSetDevice } from "../../src/rules/workout";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { brandReadings, sessions, workouts } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";

// The workout of the watch on a session: proposed, linked, taken off, and a session made of one.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));
// The times shown are those of the zone, wherever the tests run.
vi.mock("../../src/clock", async (original) => ({
  ...(await original<typeof import("../../src/clock")>()),
  timeZone: () => "Europe/Paris",
}));
const asked = vi.hoisted((): string[] => []);
vi.mock("../../src/readings/automatically", async (original) => {
  const { readings } = await original<typeof import("../../src/readings/automatically")>();
  return { readings: { ...readings, awaited: async (brand: string) => void asked.push(brand) } };
});

const TODAY = "2026-12-24";

let data: Database;
let root: Root;

const onScreen = () => document.querySelector("#contenu");
const words = () => (onScreen()?.textContent ?? "").replace(/[\u00a0\u202f]/g, " ");
const shows = (text: string) => act(() => vi.waitFor(() => expect(words()).toContain(text)));
const go = (address: string) => act(async () => open(address));
const button = (name: string) =>
  [...(onScreen()?.querySelectorAll<HTMLElement>("button, a") ?? [])].find(
    (element) =>
      (element.getAttribute("aria-label") ?? element.textContent?.trim())?.replace(/[\u00a0\u202f]/g, " ") === name,
  );
const press = (name: string) =>
  act(async () => {
    await vi.waitFor(() => expect(button(name), name).toBeDefined());
    button(name)?.click();
  });
/** The frame of the tests does not follow the links: the address is read, then opened. */
const follow = async (name: string) => {
  await act(() => vi.waitFor(() => expect(button(name), name).toBeDefined()));
  await go(button(name)?.getAttribute("href")?.slice(1) ?? "");
};
const effort = async () => {
  await go("/sessions/a");
  await act(() => vi.waitFor(() => expect(onScreen()?.querySelector('a[href="#effort"]')).not.toBeNull()));
  await act(async () => onScreen()?.querySelector<HTMLElement>('a[href="#effort"]')?.click());
};
const session = (id: string, performedOn: string, performedAt: string, isPlanned = false) => {
  const part = {
    type: "free_form",
    id: "",
    position: 0,
    description: "Libre",
    sourceKind: "manual",
    times: 1,
    blockRounds: null,
    isWarmup: false,
    sourceText: null,
    benchmarkKey: null,
    benchmarkVersion: null,
    movements: [],
  } as const;
  const input = { performedOn, performedAt, notes: null, parts: [part], planned: isPlanned, rpe: null };
  return { ...sessionCreate(input, "2026-12-23T20:00:00.000Z", () => crypto.randomUUID()), id };
};
const received = (id: string, sport: string, startsAt: string, seconds: number, meters: number | null = null) =>
  workoutSetDevice(
    workoutReceive("polar", id, sport, startsAt, seconds, 131, 170, meters, () => id),
    null,
  );
const found = (id: string) => data.find(workouts, id) as Promise<Workout>;
const connect = () =>
  data.write(save(brandReadings, { id: "polar", cursor: null, readAt: null, missedFrom: null, missedTo: null }));

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ now: new Date(`${TODAY}T11:00:00Z`), toFake: ["Date"] });
  window.scrollTo = () => {};
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
  asked.length = 0;
  data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, "2026-01-05T08:00:00.000Z");
  await data.write(save(sessions, session("a", "2026-12-23", "18:00:00")));
  storage.data = Promise.resolve(data);
  await act(async () => root.render(<App />));
});

afterEach(async () => {
  await act(async () => {
    while (places.get().length > 1) back();
    root.unmount();
  });
  vi.useRealTimers();
});

const gym = () => received("gym", "strength_training", "2026-12-23T17:05:00.000Z", 3120);
const run = () => received("run", "running", "2026-12-21T06:30:00.000Z", 1800, 5830);

it("without a watch app, nothing is offered, but a linked workout can be taken off", async () => {
  await data.write(save(workouts, gym()));
  await go("/sessions");
  await shows("Libre");
  expect(words()).not.toContain("l’associer");
  await effort();
  await shows("RPE non noté");
  expect(words()).not.toContain("Associer");
  await act(() => data.write(save(workouts, { ...gym(), sessionId: "a" })));
  await press("Dissocier la séance Polar de 18 h 05");
  await shows("Séance Polar dissociée.");
  expect(await found("gym")).toMatchObject({ sessionId: null, dismissedSessionId: "a" });
  expect(asked).toEqual([]);
});

it("the card of the list proposes the workout, which arrives while the page is open, and links it", async () => {
  await connect();
  await go("/sessions");
  await shows("Libre");
  await act(() => vi.waitFor(() => expect(asked).toEqual(["polar"])));
  await act(() => data.write(save(workouts, gym())));
  await shows("Séance Polar de 18 h 05, 52 min : l’associer ?");
  await press("Associer la séance Polar de 18 h 05 à Libre");
  await shows("Montre · 52 min");
  expect(words()).not.toContain("l’associer");
  expect((await found("gym")).sessionId).toBe("a");
});

it("a proposal that is ignored is not made again, and the workout stays in the list", async () => {
  await connect();
  await data.write(save(workouts, gym()));
  await effort();
  await shows("Musculation · moyenne 131 bpm");
  await press("Ignorer la séance Polar de 18 h 05");
  await follow("Associer une séance Polar");
  await shows("Séances Polar des 30 derniers jours, pas encore associées.");
  await shows("Musculation");
  expect((await found("gym")).dismissedSessionId).toBe("a");
});

it("the list links a workout to the session and comes back to it", async () => {
  await connect();
  await data.write(save(workouts, gym()), save(workouts, run()));
  await effort();
  await follow("Choisir une autre séance Polar");
  await shows("À Libre, mer. 23 déc. à 18:00.");
  await shows("30 min · 5,8 km");
  await press("Associer la séance Polar Musculation du mer. 23 déc. à 18:05");
  await shows("Dissocier");
  expect(places.get().at(-1)?.address).toBe("/sessions/a");
  expect((await found("gym")).sessionId).toBe("a");
});

it("a session is made of a cardio workout, then rated", async () => {
  await connect();
  await data.write(save(workouts, run()));
  await go("/sessions/a/workouts");
  await press("Créer une séance à partir de Course à pied du lun. 21 déc. à 07:30");
  await shows("Noter l’effort");
  const id = (await found("run")).sessionId ?? "";
  expect(places.get().map(({ address }) => address)).not.toContain("/sessions/a/workouts");
  expect(places.get().at(-1)?.address).toBe(`/sessions/${id}/rpe`);
  expect(await data.find(sessions, id)).toMatchObject({
    performedOn: "2026-12-21",
    performedAt: "07:30:00",
    isPlanned: false,
    parts: [{ type: "free_form", description: "Course à pied, 5,8 km" }],
  });
});

it("the list says when there is nothing, and there is none for a plan", async () => {
  await connect();
  await data.write(save(sessions, session("p", "2026-12-23", "07:00:00", true)));
  await go("/sessions/a/workouts");
  await shows("Aucune séance Polar à associer sur les 30 derniers jours.");
  await go("/sessions/p/workouts");
  await shows("Rien à afficher");
});
