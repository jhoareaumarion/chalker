import { beforeEach, expect, it, vi } from "vitest";
import { type Account, HomelabError } from "../../src/account/homelab";
import type { Posted } from "../../src/account/phone";
import { descriptionOf, PAUSE, type Report, reportQueue, titleOf } from "../../src/reports/queue";

const report = (id: string, account = "a@exemple.fr"): Report => ({
  id,
  title: "Titre",
  description: "Texte",
  diagnosis: "",
  account,
  about: { app: "0.1.0", android: "15", model: "Pixel" },
});

const kept = new Map<string, string>();
const storage = {
  getItem: (key: string) => kept.get(key) ?? null,
  setItem: (key: string, value: string) => void kept.set(key, value),
  removeItem: (key: string) => void kept.delete(key),
  key: (at: number) => [...kept.keys()][at] ?? null,
  get length() {
    return kept.size;
  },
};

let signedIn: Account;
const account = { get: () => signedIn };
const sent = vi.fn<(to: "report", value: unknown) => Promise<Posted>>();
let time: number;
const queue = () => reportQueue({ post: sent, account, storage, now: () => time });
const offline = () => Promise.reject(new HomelabError("offline"));
const answers = (status: number) => async () => ({ status, body: "" });
const ids = () => sent.mock.calls.map(([, value]) => (value as { id: string }).id);

beforeEach(() => {
  kept.clear();
  sent.mockReset().mockImplementation(answers(204));
  signedIn = { state: "signed-in", name: "a@exemple.fr" };
  time = Date.UTC(2026, 11, 26, 9);
});

it("sends what the server takes, with the phone it was written on", async () => {
  await expect(queue().send(report("1"))).resolves.toBe("sent");
  expect(sent).toHaveBeenCalledWith("report", {
    id: "1",
    title: "Titre",
    description: "Texte",
    diagnosis: "",
    appVersion: "0.1.0",
    androidVersion: "15",
    phoneModel: "Pixel",
  });
  expect(kept.size).toBe(0);
});

it("keeps one that finds no network, after the app is closed too, and sends it once", async () => {
  sent.mockImplementation(offline);
  await expect(queue().send(report("1"))).resolves.toBe("offline");
  const again = queue();
  expect(again.waiting.get().map(({ id }) => id)).toEqual(["1"]);

  sent.mockClear().mockImplementation(answers(204));
  await Promise.all([again.flush(), again.flush()]);
  await again.flush();
  expect(ids()).toEqual(["1"]);
  expect(again.waiting.get()).toEqual([]);
});

it.each([
  [429, "too-many"],
  [424, "failed"],
  [400, "failed"],
])("leaves to the form one that is answered %i", async (status, outcome) => {
  sent.mockImplementation(answers(status));
  const its = queue();
  await expect(its.send(report("1"))).resolves.toBe(outcome);
  expect(its.waiting.get()).toEqual([]);
});

it("goes on waiting while the server does not answer, and stops at the first that does not leave", async () => {
  sent.mockImplementation(offline);
  const its = queue();
  await its.send(report("1"));
  await its.send(report("2"));
  sent.mockClear().mockImplementation(answers(424));
  await its.flush();
  expect(ids()).toEqual(["1"]);
  expect(its.waiting.get().map(({ id }) => id)).toEqual(["1", "2"]);
});

/** A report that waits for a network, then a server that answers `status` when the network is back. */
const answeredInTheQueue = async (status: number) => {
  sent.mockImplementation(offline);
  const its = queue();
  await its.send(report("1"));
  sent.mockClear().mockImplementation(answers(status));
  await its.flush();
  return its;
};

it("tries one that the server has no place for only once at each opening of the app", async () => {
  const its = await answeredInTheQueue(404);
  await its.flush();
  await its.flush();
  expect(ids()).toEqual(["1"]);
  await its.flush(true);
  expect(ids()).toEqual(["1", "1"]);
  expect(its.waiting.get()).toHaveLength(1);
});

it.each([429, 424])("waits an hour after a %i, the app opened again or not", async (status) => {
  await answeredInTheQueue(status);
  time += PAUSE - 1;
  const again = queue(); // the app was closed
  await again.flush(true);
  expect(ids()).toEqual(["1"]);
  time += 1;
  sent.mockImplementation(answers(204));
  await again.flush(true);
  expect(ids()).toEqual(["1", "1"]);
  expect(again.waiting.get()).toEqual([]);
});

it("sends a report with no other account than the one it was written under", async () => {
  sent.mockImplementation(offline);
  const its = queue();
  await its.send(report("1", "a@exemple.fr"));
  sent.mockClear().mockImplementation(answers(204));
  for (const state of [{ state: "signed-out" }, { state: "signed-in", name: "b@exemple.fr" }] as Account[]) {
    signedIn = state;
    await its.flush();
  }
  expect(sent).not.toHaveBeenCalled();
  signedIn = { state: "signed-in", name: "a@exemple.fr" };
  await its.flush();
  expect(ids()).toEqual(["1"]);
});

it("forgets what waits and what is typed, and nothing else", async () => {
  sent.mockImplementation(offline);
  const its = queue();
  await its.send(report("1"));
  its.keepDraft({ id: "2", title: "T", description: "D", diagnosis: false });
  // Typed in a version that could propose a movement.
  storage.setItem("report-draft:Wall walk", "{}");
  storage.setItem("arrival", "kept");
  its.forget();
  expect([...kept.keys()]).toEqual(["arrival"]);
  expect(its.waiting.get()).toEqual([]);
});

it("reads the text as the site does", () => {
  expect(titleOf("  Le score\r\ndisparaît \n")).toBe("Le score disparaît");
  expect(descriptionOf(" a\r\nb\rc ")).toBe("a\nb\nc");
});
