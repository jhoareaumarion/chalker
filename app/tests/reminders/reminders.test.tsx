// @vitest-environment happy-dom
import { act } from "react";
import { createRoot, type Root } from "react-dom/client";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { eraseEverything } from "../../src/data/erase";
import { logbook } from "../../src/logbook";
import { places, restart } from "../../src/navigation";
import type { ReminderList } from "../../src/reminders/list";
import { followReminders, forgetReminders, openReminder, reminderState } from "../../src/reminders/reminders";
import type { Session } from "../../src/rules/session";
import Notifications from "../../src/screens/profile/notifications.page";
import { sessionInProgress } from "../../src/sessionInProgress";
import { Database, remove, save } from "../../src/storage/database";
import { freePath, openFile, RESTORED } from "../../src/storage/open";
import { sessions } from "../../src/storage/tables";
import { allSessions } from "../storage/made-up";
import { nodeSqlite } from "../storage/node";

const phone = vi.hoisted(() => ({
  set: vi.fn(async (_: ReminderList) => {}),
  state: vi.fn(async () => ({ state: "off" as const })),
  turnOn: vi.fn(async () => ({ state: "denied" as const })),
  turnOff: vi.fn(async () => ({ state: "off" as const })),
  forget: vi.fn(async () => ({ state: "off" as const })),
  test: vi.fn(async () => {}),
  addListener: vi.fn(async () => ({ remove: async () => {} })),
}));
vi.mock("../../src/reminders/phone", () => ({ phone }));
vi.mock("@capacitor/core", async (original) => ({
  ...(await original<typeof import("@capacitor/core")>()),
  Capacitor: { isNativePlatform: () => true },
}));

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));

vi.setConfig({ testTimeout: 40_000, hookTimeout: 20_000 });

let data: Database;
let sqlite: ReturnType<typeof nodeSqlite>;
let root: Root | undefined;

// A session of the made-up cases without parts to link, planned.
const [first] = [...allSessions.values()] as [Session];
const plan = {
  ...first,
  parts: [],
  plannedSets: [],
  id: "plan",
  isPlanned: true,
  performedOn: "2026-12-24",
  performedAt: "12:00:00",
};

const given = () => phone.set.mock.lastCall?.[0];
const keys = () => given()?.reminders.map(({ key }) => key);
const becomes = (expected: readonly string[]) => vi.waitFor(() => expect(keys()).toEqual(expected), 20_000);
const both = (time = "12:00:00") => [`plan|2026-12-24|${time}|before`, `plan|2026-12-24|${time}|after`];

beforeEach(async () => {
  sqlite = nodeSqlite();
  data = new Database(await openFile(sqlite));
  storage.data = Promise.resolve(data);
});

afterEach(async () => {
  act(() => root?.unmount());
  root = undefined;
  sessionInProgress.set(null);
  restart("/");
  await data.close();
});

it("gives the phone the reminders after each change, down to none once everything is erased", async () => {
  followReminders();
  // Nothing is given before the opening has said whether a run goes on.
  await new Promise((done) => setTimeout(done, 100));
  expect(phone.set).not.toHaveBeenCalled();
  logbook.set(true);
  await becomes([]);

  await data.write(save(sessions, plan));
  await becomes(both());
  await data.write(save(sessions, { ...plan, performedAt: "18:00:00" }));
  await becomes(both("18:00:00"));
  await data.write(save(sessions, { ...plan, isPlanned: false }));
  await becomes([]);
  await data.write(save(sessions, plan));
  await becomes(both());
  await data.write(remove(sessions, "plan"));
  await becomes([]);
  await data.write(save(sessions, plan));
  await becomes(both());
  // As the copy of the site does (#1090): a database made aside takes the place of this one.
  await data.copyTo(await freePath(sqlite, RESTORED));
  await data.write(remove(sessions, "plan"));
  await becomes([]);
  await data.replaceWith(sqlite, RESTORED);
  await becomes(both());

  sessionInProgress.set("plan");
  await vi.waitFor(() => expect(given()?.held).toBe("plan"));

  await eraseEverything(data, {
    eraseCopies: async () => {},
    backing: { stop: async () => async () => {}, forget: async () => {} },
    eraseBackups: false,
    forgetReminders,
    forgetConnections: async () => {},
    signOut: async () => {},
    forgetReports: () => {},
  });
  expect(phone.forget).toHaveBeenCalled();
  await becomes([]);
});

it("opens the page of a notification over Accueil, and no other address", () => {
  restart("/", "/prs", "/prs/new");

  openReminder("/sessions/12/edit");
  expect(places.get().map(({ address }) => address)).toEqual(["/", "/sessions/12/edit"]);
  openReminder("/records/offers");
  expect(places.get().at(-1)?.address).toBe("/sessions/12/edit");

  sessionInProgress.set("another");
  openReminder("/sessions/13");
  expect(places.get().map(({ address }) => address)).toEqual(["/", "/sessions/12/edit", "/sessions/13"]);
});

it("says whether the reminders are on, and how to unblock them", async () => {
  reminderState.set("off");
  const element = document.body.appendChild(document.createElement("div"));
  root = createRoot(element);
  await act(async () => root?.render(<Notifications.Content />));
  expect(element.textContent).toContain("Les notifications sont désactivées sur cet appareil.");

  const turnOn = [...element.querySelectorAll("button")].find((b) => b.textContent === "Activer les notifications");
  await act(async () => turnOn?.click());

  expect(phone.turnOn).toHaveBeenCalledWith({ channel: "Rappels de séance" });
  expect(element.textContent).toContain("Autorise-les dans les réglages d'Android.");
  expect(element.querySelector("button")).toBeNull();
});
