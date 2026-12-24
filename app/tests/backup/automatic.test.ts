import { afterAll, beforeAll, beforeEach, expect, it, vi } from "vitest";
import type { Account } from "../../src/account/homelab";
import { automaticBackups } from "../../src/backup/automatic";
import type { BackupPhone, BackupState } from "../../src/backup/phone";
import { failureNote, lateText, megabytes, noticeText, rowNote } from "../../src/backup/words";
import { type Store, store } from "../../src/store";

const last = { id: "1", receivedAt: "2026-12-14T02:07:00+00:00", size: 4_000_000 };
const off: BackupState = { on: false, ended: 0, late: false };
const on: BackupState = { ...off, on: true };

let state: BackupState;
let listeners: Record<string, (data: unknown) => unknown>;
let calls: string[];
let day: string;
let kept: string | null;
let account: Store<Account>;

const phone = {
  follow: async () => state,
  state: async () => state,
  turnOn: async () => state,
  turnOff: async () => state,
  now: async () => void calls.push("now"),
  list: async () => ({ backups: [last] }),
  forget: async () => void calls.push("forget"),
  copied: async ({ done }: { done: boolean }) => void calls.push(`copied ${done}`),
  addListener: async (name: string, listener: (data: unknown) => unknown) => {
    listeners[name] = listener;
    return { remove: async () => {} };
  },
} as unknown as BackupPhone;

let copy: () => Promise<void>;
const newBackups = async () => {
  const backups = automaticBackups(
    phone,
    async () => ({ copyTo: () => copy() }),
    {
      read: () => kept,
      write: (put) => {
        kept = put;
      },
      forget: () => {
        kept = null;
      },
    },
    () => day,
  );
  await backups.open(account);
  return backups;
};
const settled = () => new Promise((resolve) => setTimeout(resolve));
const says = async (next: BackupState) => {
  state = next;
  listeners.changed?.({});
  await settled();
};

// The hours are those of the phone.
beforeAll(() => void vi.stubEnv("TZ", "Europe/Paris"));
afterAll(() => void vi.unstubAllEnvs());

beforeEach(() => {
  state = on;
  listeners = {};
  calls = [];
  day = "a day";
  kept = null;
  account = store<Account>({ state: "opening" });
  copy = async () => {};
});

it("« Sauvegarde faite » is said once the homelab has it, not when another try ends or fails", async () => {
  const backups = await newBackups();
  await backups.now();
  expect(calls).toEqual(["now"]);
  // The worker has not started.
  expect(backups.get()).toMatchObject({ running: { done: 0, total: 0 }, made: false });
  await says(on);
  expect(backups.get().running).toBeDefined();
  await says({ ...on, running: { done: 0, total: 4 } });
  listeners.progress?.({ done: 2, total: 4 });
  expect(backups.get().running).toEqual({ done: 2, total: 4 });
  await says({ ...on, ended: 1, last });
  expect(backups.get()).toMatchObject({ last, made: true });
  expect(backups.get().running).toBeUndefined();
  backups.seen();
  expect(backups.get().made).toBe(false);

  await backups.now();
  await says({ ...on, ended: 2, last, failed: "offline" });
  expect(backups.get()).toMatchObject({ failed: "offline", made: false });
  expect(failureNote(backups.get())).toBe(
    "Pas de réseau. Celle du 14 déc. 2026 à 03:07 est toujours là. Chalker réessaiera tout seul.",
  );
  // The night after, with nobody asking.
  await says({ ...on, ended: 3, last });
  expect(backups.get().made).toBe(false);
});

it("Accueil warns until « Plus tard », and again the next day", async () => {
  state = { ...on, late: true, last };
  const backups = await newBackups();
  expect(backups.warns.get()).toBe(true);
  backups.later();
  expect(backups.warns.get()).toBe(false);
  await backups.refresh();
  expect(backups.warns.get()).toBe(false);
  day = "the next one";
  await backups.refresh();
  expect(backups.warns.get()).toBe(true);
});

it("the worker gets its copy, or is told that there is none", async () => {
  await newBackups();
  await listeners.copy?.({ path: "/there" });
  copy = () => Promise.reject(new Error("full"));
  await listeners.copy?.({ path: "/there" });
  expect(calls).toEqual(["copied true", "copied false"]);
});

it("signing in again makes the backup that waited for it", async () => {
  state = { ...on, failed: "signed-out", last };
  await newBackups();
  account.set({ state: "signed-out" });
  account.set({ state: "signed-in", name: "athlete@exemple.fr" });
  expect(calls).toEqual(["now"]);
});

it("erasing everything stops them, and turns them on again when it fails", async () => {
  state = { ...on, late: true, last };
  const backups = await newBackups();
  backups.later();
  phone.turnOff = async ({ erase }) => {
    calls.push(`off ${erase}`);
    return off;
  };
  const again = await backups.stop(true);
  expect(backups.get().on).toBe(false);
  await again();
  expect(backups.get().on).toBe(true);
  await backups.stop(false);
  await backups.forget();
  expect(calls).toEqual(["off true", "off false", "forget"]);
  expect(kept).toBeNull();
  expect(backups.warns.get()).toBe(false);
});

it("the words of each state", () => {
  vi.setSystemTime("2026-12-23T18:04:00+01:00");
  const shown = (more: Partial<BackupState>) => ({ ...on, made: false, ...more });
  expect(rowNote({ ...off, made: false })).toEqual({ note: "Désactivées", warns: false });
  expect(rowNote(shown({ last })).note).toBe("Dernière\u202f: 14 déc. 2026 à 03:07");
  expect(rowNote(shown({ last, late: true }))).toEqual({ note: "Aucune depuis le 14 déc. 2026", warns: true });
  expect(rowNote(shown({ running: { done: 0, total: 0 } })).note).toBe("Première sauvegarde en cours");
  expect(rowNote(shown({}))).toEqual({ note: "Aucune pour l’instant", warns: false });
  expect(rowNote(shown({ failed: "signed-out", last })).note).toBe("En pause\u202f: connecte-toi");
  const others = shown({ failed: "other-account", last });
  expect(rowNote(others)).toEqual({ note: "En pause\u202f: autre compte connecté", warns: true });
  expect(failureNote(others)).toBe(null); // the pause says it
  expect(noticeText(shown({ last })).title).toBe("Aucune sauvegarde depuis le 14 déc. 2026");
  expect(lateText(shown({ last }))).toEqual({
    title: "Aucune depuis 9 jours",
    note: "Ce que tu as noté depuis est seulement sur ce téléphone. Laisse-le avec du réseau, ou sauvegarde maintenant.",
  });
  // One that the athlete has to do something about promises nothing.
  expect(failureNote(shown({ failed: "full" }))).toBe("Il n’y a plus de place pour tes sauvegardes.");
  expect(megabytes({ done: 1_960_000, total: 4_020_000 })).toEqual({ done: "2", total: "4" });
  expect(megabytes({ done: 0, total: 40_000 })).toEqual({ done: "0", total: "0,1" });
  expect(megabytes({ done: 52_400_000, total: 104_800_000 })).toEqual({ done: "52", total: "105" });
  vi.useRealTimers();
});

it("a phone that another one replaced says so, and is not tried in vain", () => {
  const paused = { ...on, made: false, failed: "other-phone" as const, last };
  expect(rowNote(paused)).toEqual({ note: "En pause\u202f: autre téléphone", warns: true });
  expect(failureNote(paused)).toBe(null); // the pause says it
});
