import { type Account, HomelabError } from "../account/homelab";
import type { AboutPhone, Posted } from "../account/phone";
import { type Store, store } from "../store";

// The reports of a bug (#1134): what is typed, and those that wait for a network. Both are kept in localStorage, which is
// in the data of the app: in no backup and in no file of the athlete, and erased with their data.

export const TITLE_MAX_LENGTH = 100;
export const DESCRIPTION_MAX_LENGTH = 4000;

const WAITING = "report-waiting";
const DRAFT = "report-draft";

/** What is in the form. `id` is new at each change: the server makes one issue of the same report sent twice. */
export interface Draft {
  readonly id: string;
  readonly title: string;
  readonly description: string;
  readonly diagnosis: boolean;
}

/** A report as it is sent, and the account it was written under: it leaves with no other. */
export interface Report {
  readonly id: string;
  readonly title: string;
  readonly description: string;
  /** Empty without one. */
  readonly diagnosis: string;
  readonly account: string;
  readonly about: AboutPhone;
}

export type Outcome = "sent" | "offline" | "signed-out" | "not-member" | "too-many" | "failed";

/** The rules of the site (BugReports.cs): one line for the title, spaces trimmed. */
export const titleOf = (typed: string) => typed.replace(/\r\n|\r|\n/g, " ").trim();
export const descriptionOf = (typed: string) => typed.replace(/\r\n|\r/g, "\n").trim();

export interface Outside {
  readonly post: (to: "report", value: unknown) => Promise<Posted>;
  readonly account: Pick<Store<Account>, "get">;
  readonly storage?: Pick<Storage, "getItem" | "setItem" | "removeItem" | "key" | "length">;
}

export function reportQueue({ post, account, storage = localStorage }: Outside) {
  const read = <T>(key: string): T | null => {
    try {
      return JSON.parse(storage.getItem(key) ?? "null") as T | null;
    } catch {
      return null;
    }
  };
  const waiting = store<readonly Report[]>(read<Report[]>(WAITING) ?? []);
  const keep = (next: readonly Report[]) => {
    if (next.length === 0) storage.removeItem(WAITING);
    else storage.setItem(WAITING, JSON.stringify(next));
    waiting.set(next);
  };
  const remove = (id: string) => keep(waiting.get().filter((report) => report.id !== id));
  /** One sending of a report at a time, whoever asks. */
  const sending = new Map<string, Promise<Outcome>>();

  async function attempt({ id, title, description, diagnosis, about }: Report): Promise<Outcome> {
    try {
      const { status } = await post("report", {
        id,
        title,
        description,
        diagnosis,
        appVersion: about.app,
        androidVersion: about.android,
        phoneModel: about.model,
      });
      if (status >= 200 && status < 300) return "sent";
      return status === 429 ? "too-many" : "failed";
    } catch (error) {
      const problem = error instanceof HomelabError ? error.problem : null;
      return problem === "offline" || problem === "signed-out" || problem === "not-member" ? problem : "failed";
    }
  }

  function once(report: Report): Promise<Outcome> {
    let under = sending.get(report.id);
    if (!under) {
      under = attempt(report).finally(() => sending.delete(report.id));
      sending.set(report.id, under);
    }
    return under;
  }

  const draftKey = (movement: string) => (movement ? `${DRAFT}:${movement}` : DRAFT);

  return {
    waiting: { get: waiting.get, subscribe: waiting.subscribe },

    /** What was typed on the form, or on that of a movement to add. */
    draft: (movement = "") => read<Draft>(draftKey(movement)),
    keepDraft: (draft: Draft, movement = "") => storage.setItem(draftKey(movement), JSON.stringify(draft)),
    dropDraft: (movement = "") => storage.removeItem(draftKey(movement)),

    /**
     * What « Envoyer » does. Kept first, so that the end of the app loses nothing. It stays among those that wait when it
     * could not leave for want of a network; after any other failure the form keeps the text.
     */
    async send(report: Report): Promise<Outcome> {
      keep([...waiting.get().filter((other) => other.id !== report.id), report]);
      const outcome = await once(report);
      if (outcome !== "offline") remove(report.id);
      return outcome;
    },

    /** Sends those that wait and are of the account that is signed in; the first that does not leave stops the others. */
    async flush() {
      for (const report of waiting.get()) {
        const now = account.get();
        if (now.state !== "signed-in" || now.name !== report.account) continue;
        if (!waiting.get().some((other) => other.id === report.id)) continue; // deleted meanwhile
        if ((await once(report)) !== "sent") return;
        remove(report.id);
      }
    },

    remove,

    /** For erasing everything: what waits and what is typed. */
    forget() {
      const keys = Array.from({ length: storage.length }, (_, at) => storage.key(at));
      for (const key of keys) if (key?.startsWith("report-")) storage.removeItem(key);
      waiting.set([]);
    },
  };
}
