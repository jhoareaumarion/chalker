import { beforeEach, expect, it, vi } from "vitest";
import { type Account, HomelabError } from "../../src/account/homelab";
import type { Posted } from "../../src/account/phone";
import { movementQueue } from "../../src/reports/movements";
import { PAUSE } from "../../src/reports/queue";
import type { Movement } from "../../src/rules/movement";

// The data of a movement the athlete added is asked for by itself (#1390).

const movement = (id: string, isLift = false): Movement => ({
  id,
  name: `Movement ${id}`,
  nameKey: `movement ${id}`,
  isLift,
  createdByAthleteId: "athlete",
  createdAt: "2027-01-01T09:00:00.000Z",
  completedAt: null,
  completionNotifiedAt: null,
  completionSeenAt: null,
});

const kept = new Map<string, string>();
const storage = {
  getItem: (key: string) => kept.get(key) ?? null,
  setItem: (key: string, value: string) => void kept.set(key, value),
  removeItem: (key: string) => void kept.delete(key),
};
let signedIn: Account;
const account = { get: () => signedIn };
const sent = vi.fn<(to: "movement", value: unknown) => Promise<Posted>>();
let time: number;
const queue = () => movementQueue({ post: sent, account, storage, now: () => time });
const answers = (status: number) => async () => ({ status, body: "" });
const fails = (problem: "offline" | "signed-out" | "unavailable") => () => Promise.reject(new HomelabError(problem));
const ids = () => sent.mock.calls.map(([, value]) => (value as { id: string }).id);

beforeEach(() => {
  kept.clear();
  sent.mockReset().mockImplementation(answers(204));
  signedIn = { state: "signed-in", name: "a@exemple.fr" };
  time = Date.UTC(2027, 0, 1, 9);
});

it("asks for each movement once, with its name and nothing of the athlete", async () => {
  const its = queue();
  its.ask([movement("1"), movement("2", true)]);
  await Promise.all([its.flush(), its.flush(true)]);
  expect(sent.mock.calls).toEqual([
    ["movement", { id: "1", name: "Movement 1", lift: false }],
    ["movement", { id: "2", name: "Movement 2", lift: true }],
  ]);
  expect(kept.size).toBe(0);
});

it("sends nothing when nothing is added", async () => {
  queue().ask([]);
  await queue().flush(true);
  expect(sent).not.toHaveBeenCalled();
  expect(kept.size).toBe(0);
});

it("sends one that is added while another leaves", async () => {
  const its = queue();
  sent.mockImplementationOnce(async () => {
    its.ask([movement("2")]);
    return { status: 204, body: "" };
  });
  its.ask([movement("1")]);
  await its.flush();
  expect(ids()).toEqual(["1", "2"]);
  expect(kept.size).toBe(0);
});

it("waits for a sign-in, after the app is closed too", async () => {
  signedIn = { state: "signed-out" };
  queue().ask([movement("1")]);
  const again = queue();
  await again.flush(true);
  expect(sent).not.toHaveBeenCalled();

  signedIn = { state: "signed-in", name: "b@exemple.fr" };
  await again.flush();
  expect(ids()).toEqual(["1"]);
  expect(kept.size).toBe(0);
});

it("waits for a network, and the first that does not leave stops the others", async () => {
  sent.mockImplementation(fails("offline"));
  const its = queue();
  its.ask([movement("1"), movement("2")]);
  await its.flush();
  expect(new Set(ids())).toEqual(new Set(["1"]));

  sent.mockClear().mockImplementation(answers(204));
  await its.flush();
  expect(ids()).toEqual(["1", "2"]);
});

it.each([404, 500])("after a %i, tries again only when the app is opened", async (status) => {
  sent.mockImplementation(answers(status));
  const its = queue();
  its.ask([movement("1")]);
  await its.flush();
  await its.flush();
  expect(ids()).toEqual(["1"]);
  await its.flush(true);
  expect(ids()).toEqual(["1", "1"]);
});

it.each([429, 424])("after a %i, waits for an hour", async (status) => {
  sent.mockImplementation(answers(status));
  const its = queue();
  its.ask([movement("1")]);
  await its.flush();
  await its.flush(true);
  expect(ids()).toEqual(["1"]);

  time += PAUSE;
  sent.mockImplementation(answers(204));
  await its.flush(true);
  expect(ids()).toEqual(["1", "1"]);
  expect(JSON.parse(kept.get("movement-requests") ?? "[]")).toEqual([]);
});

it("forgets one that the server refuses for good", async () => {
  sent.mockImplementationOnce(answers(400));
  const its = queue();
  its.ask([movement("1"), movement("2")]);
  await its.flush();
  expect(ids()).toEqual(["1", "2"]);
  expect(kept.size).toBe(0);
});

it("never fails, even with no room left on the phone", () => {
  const full = {
    ...storage,
    setItem: () => {
      throw new Error("QuotaExceededError");
    },
  };
  expect(() => movementQueue({ post: sent, account, storage: full }).ask([movement("1")])).not.toThrow();
});

it("erases those that wait", async () => {
  signedIn = { state: "signed-out" };
  const its = queue();
  its.ask([movement("1")]);
  its.forget();
  expect(kept.size).toBe(0);
});
