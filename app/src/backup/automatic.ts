import type { Account } from "../account/homelab";
import type { Database } from "../storage/database";
import { mark } from "../storage/mark";
import { type Store, store } from "../store";
import type { Kept } from "../update/offer";
import type { BackupPhone, BackupState, StoredBackup } from "./phone";

/** What the screens show: nothing is known in a browser, nor before the phone has answered. */
export type Backing = BackupState & {
  /** How the one that the athlete asked for on this page ended; none until then. */
  readonly made: boolean;
};

const off: Backing = { on: false, ended: 0, late: false, made: false };

/**
 * The backups that are made on their own (#1093), as Backups.java tells them. They do not need the page: it shows them,
 * and copies the database for them while it is on screen, so that its own writes wait for the copy.
 */
export function automaticBackups(
  phone: BackupPhone,
  data: () => Promise<Pick<Database, "copyTo">>,
  kept: Kept & { forget: () => void },
  today = () => new Date().toDateString(),
) {
  const state = store<Backing>(off);
  /** Accueil warns; not after « Plus tard », until the next day. */
  const warns = store(false);
  let asked: number | null = null; // the tries that had ended when the athlete asked for one
  let question = 0;

  function show(next: BackupState) {
    const waits = asked !== null && next.on && next.ended <= asked;
    const made = asked !== null && !waits ? next.on && !next.failed : state.get().made && !next.running;
    if (!waits) asked = null;
    // Between the press and the start of the worker.
    state.set({ ...next, ...(waits && !next.running && { running: { done: 0, total: 0 } }), made });
    warns.set(next.on && next.late && kept.read() !== today());
  }

  /** The last question alone is answered: the answers may cross. */
  async function ask(answer: Promise<BackupState>) {
    const mine = ++question;
    const next = await answer;
    if (mine === question) show(next);
  }

  const refresh = () => ask(phone.state()).catch(() => {}); // what is shown stays

  return {
    get: state.get,
    subscribe: state.subscribe,
    warns: { get: warns.get, subscribe: warns.subscribe },
    refresh,

    /** Once, when the app opens. */
    async open(account: Pick<Store<Account>, "get" | "subscribe">) {
      await phone.addListener("changed", () => void refresh());
      await phone.addListener("progress", (running) => {
        if (state.get().running) state.set({ ...state.get(), running });
      });
      await phone.addListener("copy", async ({ path }) => {
        const done = await data()
          .then((database) => database.copyTo(path))
          .then(
            () => true,
            () => false,
          );
        await phone.copied({ done });
      });
      let known = account.get().state;
      account.subscribe(() => {
        const before = known;
        known = account.get().state;
        if (before === "opening") return; // nothing has changed for the phone
        // What waited for the sign-in; on a page or not, nothing else would start it before the night.
        if (known === "signed-in" && state.get().on) void this.now();
        else void refresh();
      });
      await ask(phone.follow({ mark }));
    },

    /** « Sauvegarder maintenant ». */
    async now() {
      asked = state.get().ended;
      state.set({ ...state.get(), made: false, running: { done: 0, total: 0 } });
      try {
        await phone.now();
      } catch {
        asked = null;
        await refresh();
      }
    },

    /** « Plus tard », on Accueil. */
    later() {
      kept.write(today());
      warns.set(false);
    },

    /** The page of the backups is left: what it said was read. */
    seen() {
      if (state.get().made) state.set({ ...state.get(), made: false });
    },

    /** With the key that the athlete has just checked. */
    turnOn() {
      asked = state.get().ended;
      return ask(phone.turnOn({ again: false }));
    },

    /** Fails with the code of a BackupProblem, and the backups stay on. */
    turnOff: (erase: boolean) => ask(phone.turnOff({ erase })),

    /**
     * For erasing everything (#1112): no backup leaves the phone any more, and those that were made go when `erase`.
     * Fails before anything of the phone has changed. Gives what turns them on again, if the rest cannot be erased.
     */
    async stop(erase: boolean): Promise<() => Promise<void>> {
      // The phone knows, even when the page has not heard yet.
      const { on } = await phone.state().catch(() => state.get());
      if (on || erase) await ask(phone.turnOff({ erase }));
      return async () => {
        if (on) await ask(phone.turnOn({ again: true }));
      };
    },

    /** The recovery key, and all that the backups keep on this phone, once they are stopped. Fails when the key stays. */
    async forget() {
      await phone.forget();
      kept.forget();
      state.set(off);
      warns.set(false);
    },

    /** « Sauvegarder ce téléphone », in place of another one. */
    takeOver() {
      asked = state.get().ended;
      return ask(phone.takeOver());
    },

    /** The logbook of a backup is in place: they go on, with the key that was typed or that of this phone, "own". */
    async restored({ id, receivedAt, size }: StoredBackup, account: string, key: string | null) {
      const answer = phone.restored({ id, receivedAt, size, account, ...(key !== null && { key }) });
      await ask(answer.then(({ ownKey: _, ...state }) => state));
      return (await answer).ownKey ? "own" : "same";
    },

    /** What the homelab has, or null when it cannot be asked now. */
    list: () =>
      phone.list().then(
        ({ backups }) => backups,
        () => null,
      ),

    /** The key that the athlete typed, in place of the one the phone lost. */
    keepKey: (key: string) => ask(phone.keepKey({ key })),
  };
}
