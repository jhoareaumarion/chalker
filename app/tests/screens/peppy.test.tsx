// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { App } from "../../src/App";
import { peppy } from "../../src/bookings/automatically";
import type { CalendarReading } from "../../src/bookings/phone";
import { followConnections } from "../../src/connections/connections";
import { logbook } from "../../src/logbook";
import { open, places, restart } from "../../src/navigation";
import { type BookedEvent, openBookings } from "../../src/rules/bookings";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes, bookings, movements, sessions } from "../../src/storage/tables";
import { allSessions, athlete, someMovements } from "../storage/made-up";
import { nodeSqlite } from "../storage/node";

// Connecting Peppy and the classes that come, on a real database and a phone made up here: the states of the mockup
// cours-peppy.html, whose numbers are in the names.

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
  connected: false,
  /** What Android answers to the question: "never" when it asks no more. */
  answer: "yes" as "yes" | "no" | "never",
  reading: { state: "read", events: [] } as unknown,
  settings: 0,
  fails: false,
}));
vi.mock("../../src/bookings/phone", () => ({
  peppyPhone: {
    state: async () => ({ connected: phone.connected }),
    connect: async () => {
      if (phone.answer === "yes") phone.connected = true;
      return { connected: phone.connected, asks: phone.answer !== "never" };
    },
    disconnect: async () => {
      if (phone.fails) throw new Error("No");
      phone.connected = false;
    },
    read: async () => (phone.connected ? phone.reading : { state: "off" }),
    openSettings: async () => void phone.settings++,
  },
}));
vi.mock("../../src/connections/phone", () => ({
  connectionsPhone: {
    open: async () => ({ polar: "none", withings: "none" }),
    addListener: async () => {},
  },
}));

const LIMIT = 20_000;
vi.setConfig({ testTimeout: 3 * LIMIT, hookTimeout: LIMIT });

const TODAY = "2026-12-26";
const openGym: BookedEvent = {
  id: "7",
  name: "Open Gym - Mezzanine",
  day: "2026-12-31",
  startsAt: "08:30:00",
  endsAt: "10:00:00",
};
const wod: BookedEvent = { id: "9", name: "WOD", day: "2027-01-04", startsAt: "18:30:00", endsAt: "19:30:00" };
const calendar = (...events: BookedEvent[]): CalendarReading => ({ state: "read", events });

let data: Database;
let root: Root;
const plain = (text: string | null | undefined) => text?.replace(/\s+/g, " ") ?? "";
const text = () => plain(document.querySelector("#contenu")?.textContent);
const waitFor = (expected: () => unknown) =>
  vi.waitFor(async () => {
    await act(async () => {});
    await expected();
  }, LIMIT);
const shows = (...texts: string[]) =>
  waitFor(() => {
    for (const one of texts) expect(text()).toContain(one);
  });
const click = async (name: string) => {
  const named = (element: HTMLElement) => plain(element.getAttribute("aria-label") ?? element.textContent).trim();
  let found: HTMLElement | undefined;
  await waitFor(() => {
    // The question of a dialog is over the page, and its button comes last.
    found = [...document.querySelectorAll<HTMLElement>("button, a")].findLast((one) => named(one) === name);
    expect(found, `« ${name} » in ${text()}`).toBeDefined();
  });
  await act(async () => found?.click());
};
const go = (address: string) => act(async () => open(address));
const address = () => places.get().at(-1)?.address;

async function start(connected = false, ...events: BookedEvent[]) {
  phone.connected = connected;
  phone.reading = calendar(...events);
  await act(async () => {
    root.render(<App />);
    await peppy.open();
    await peppy.read();
  });
}

beforeEach(async () => {
  Object.assign(globalThis, { IS_REACT_ACT_ENVIRONMENT: true });
  vi.useFakeTimers({ now: new Date(`${TODAY}T17:42:00Z`), toFake: ["Date"] });
  window.scrollTo = () => {};
  Object.assign(phone, { answer: "yes", settings: 0, fails: false });
  data = new Database(await openFile(nodeSqlite()));
  await data.write(save(athletes, athlete), ...someMovements.map((one) => save(movements, one)));
  storage.data = Promise.resolve(data);
  logbook.set(true);
  followConnections();
  document.body.innerHTML = "<div></div>";
  root = createRoot(document.querySelector("div") as HTMLElement);
});

afterEach(async () => {
  await act(async () => {
    restart("/");
    root.unmount();
  });
  await data.close();
  vi.useRealTimers();
});

it("1a to 1e: it is connected from the catalogue, once Android has given the calendar", async () => {
  await start(false, openGym);
  phone.reading = calendar(openGym);
  await go("/profile/apps");
  await shows("Peppy", "Tes cours réservés");
  const tile = [...document.querySelectorAll<HTMLElement>(".app-tile")].find((one) =>
    one.textContent?.includes("Peppy"),
  );
  expect(tile?.querySelector("img")?.getAttribute("src")).toContain("peppy");
  await act(async () => tile?.querySelector("a")?.click());
  await go("/profile/apps/peppy/connect");
  await shows("Chalker lira dans le calendrier", "Le calendrier Peppy, et lui seul.", "Dis-le aussi à Chalker");
  expect(await data.all(bookings)).toEqual([]);
  await click("Continuer");
  await shows("Calendrier lu aujourd’hui à 18:42", "1 cours à venir : Open Gym - Mezzanine, jeu. 31 déc. à 8:30.");
  expect(address()).toBe("/profile/apps/peppy");
  await go("/profile");
  await shows("Calendrier lu à 18:42");
});

it("1c: refused, it says so; once Android asks no more, its settings do it", async () => {
  await start();
  await go("/profile/apps/peppy/connect");
  phone.answer = "no";
  await click("Continuer");
  await shows("Peppy n’est pas connecté", "Rien n’a changé dans Chalker.");
  phone.answer = "never";
  await click("Continuer");
  await click("Ouvrir les réglages d’Android");
  expect(phone.settings).toBe(1);
  // Back from the settings, where the permission was given.
  phone.answer = "yes";
  await act(async () => document.dispatchEvent(new Event("visibilitychange")));
  await waitFor(() => expect(address()).toBe("/profile/apps/peppy"));
  await shows("Aucun cours à venir.");
});

it("1g: without a calendar « Peppy », it says what to do in Peppy", async () => {
  await start(true);
  phone.reading = { state: "missing" };
  await act(() => peppy.read());
  await go("/profile/apps/peppy");
  await shows("Aucun calendrier Peppy sur ce téléphone", "puis réserve un cours", "Déconnecter Peppy");
});

it("1h: a permission taken back is said on Accueil, and removes nothing", async () => {
  await start(true, openGym);
  phone.reading = { state: "refused" };
  await act(() => peppy.read());
  await shows("Chalker ne lit plus tes cours Peppy", "Open Gym - Mezzanine");
  await click("Ouvrir les réglages");
  expect(phone.settings).toBe(1);
  phone.reading = calendar(openGym);
  await act(() => peppy.read());
  await waitFor(() => expect(text()).not.toContain("Chalker ne lit plus"));
});

it("1i: disconnected, the classes go and the sessions stay; a failure changes nothing", async () => {
  await start(true, openGym, wod);
  const [session] = [...allSessions.values()];
  if (!session) throw new Error("No session");
  await data.write(save(sessions, session));
  await go("/profile/apps/peppy");
  await shows("2 cours à venir. Le prochain : Open Gym - Mezzanine, jeu. 31 déc. à 8:30.");
  phone.fails = true;
  await click("Déconnecter Peppy");
  await click("Déconnecter");
  await waitFor(() => expect(plain(document.body.textContent)).toContain("Peppy n’a pas été déconnecté"));
  expect(await data.all(bookings)).toHaveLength(2);
  phone.fails = false;
  await click("Déconnecter");
  await shows("Peppy est déconnecté", "Tes séances restent.", "Aucune appli connectée.");
  expect(await data.all(bookings)).toEqual([]);
  expect(await data.count("sessions")).toBe(1);
});

it("2a and 2d: the next class is on Accueil before its day, and all of them are in Séances", async () => {
  await start(true, wod, openGym);
  await shows("À faire", "Open Gym - Mezzanine", "Jeu. 31 déc. · 8:30 – 10:00", "Réservé dans Peppy");
  expect(text()).not.toContain("WOD");
  await go("/sessions");
  await shows("WOD", "Peppy · 18:30 – 19:30", "Open Gym - Mezzanine", "Réservé");
  const list = plain(document.querySelector("#contenu ul.stack-sm")?.textContent);
  expect(list.indexOf("WOD")).toBeLessThan(list.indexOf("Open Gym"));
  expect(list).not.toContain("Planifiée");
  // The day has the mark of a plan.
  expect(document.querySelector('[aria-label*="jeudi 31 décembre"]')?.getAttribute("aria-label")).toContain(
    "planifiée",
  );
});

it("3a: « Je n'y vais plus » takes the class away at once, and it can be put back", async () => {
  await start(true, openGym, wod);
  await click("Je n’y vais plus, Open Gym - Mezzanine");
  // The next one takes its place.
  await shows("Cours retiré", "Pense à l’annuler aussi dans Peppy", "WOD");
  expect(text()).not.toContain("Open Gym");
  // Its event is still in the calendar.
  await act(() => peppy.read());
  expect(text()).not.toContain("Open Gym");
  await click("Remettre le cours");
  await shows("Open Gym - Mezzanine");
  expect(text()).not.toContain("Cours retiré");

  await go("/sessions");
  await click("Je n’y vais plus, Open Gym - Mezzanine");
  await shows("Cours retiré");
  // Said once: the page is left. Booked again, the class is another event.
  await go("/");
  expect(text()).not.toContain("Cours retiré");
  phone.reading = calendar(openGym, wod, { ...openGym, id: "108" });
  await act(() => peppy.read());
  await shows("Open Gym - Mezzanine");
  // The event leaves the calendar: its class goes with it.
  phone.reading = calendar(wod);
  await act(() => peppy.read());
  await waitFor(() => expect(text()).not.toContain("Open Gym"));
  expect(await data.all(bookings)).toEqual([{ ...wod, notGoing: false }]);
});

it("a class with two events goes whole, and one that left the calendar is not put back", async () => {
  await start(true, openGym, { ...openGym, id: "108" });
  await click("Je n’y vais plus, Open Gym - Mezzanine");
  await shows("Cours retiré", "Rien de prévu aujourd’hui.");
  expect((await data.all(bookings)).map(({ notGoing }) => notGoing)).toEqual([true, true]);
  phone.reading = calendar();
  await act(() => peppy.read());
  await click("Remettre le cours");
  await waitFor(() => expect(text()).not.toContain("Cours retiré"));
  expect(await data.all(bookings)).toEqual([]);
});

it("a class whose time has a session is shown once, by its session", async () => {
  const [session] = [...allSessions.values()];
  if (!session) throw new Error("No session");
  await data.write(
    save(sessions, {
      ...session,
      isPlanned: true,
      rpe: null,
      durationSeconds: null,
      durationSource: null,
      performedOn: openGym.day,
      performedAt: "08:15:00",
    }),
  );
  await start(true, openGym);
  // Accueil keeps the plan until its day, with its class.
  await shows("Jeu. 31 déc. · 8:30 – 10:00", "Open Gym - Mezzanine · Réservé dans Peppy");
  expect(document.querySelectorAll(".todo-card")).toHaveLength(1);
  await go("/sessions");
  await shows("Planifiée");
  expect(text()).not.toContain("Open Gym");
});

it("a class goes at the end of its day, without a reading", () => {
  const kept = [{ ...openGym, notGoing: false }];
  expect(openBookings(kept, [], openGym.day)).toHaveLength(1);
  expect(openBookings(kept, [], "2027-01-01")).toEqual([]);
  expect(openBookings([...kept, { ...openGym, id: "108", notGoing: false }], [], TODAY)).toHaveLength(1);
  expect(openBookings([{ ...openGym, notGoing: true }], [], TODAY)).toEqual([]);
});
