import { type Account, HomelabError } from "../account/homelab";
import type { Posted } from "../account/phone";
import type { Movement } from "../rules/movement";
import type { Store } from "../store";
import { PAUSE } from "./queue";

// The movements the athlete added, whose data is asked for as on the site (#1390, ADR 0024). Those that have not left are
// kept in localStorage, as the reports are: in no backup, and erased with the data. Nothing of it is ever shown.

const WAITING = "movement-requests";
const WAIT = "movement-requests-wait";

/** All that leaves. `id` is the one of the movement on this phone: the server makes one issue of the same one sent twice. */
interface Request {
  readonly id: string;
  readonly name: string;
  readonly lift: boolean;
}

export interface Outside {
  readonly post: (to: "movement", value: unknown) => Promise<Posted>;
  readonly account: Pick<Store<Account>, "get">;
  readonly storage?: Pick<Storage, "getItem" | "setItem" | "removeItem">;
  /** Milliseconds. */
  readonly now?: () => number;
}

export function movementQueue({ post, account, storage = localStorage, now = Date.now }: Outside) {
  const read = <T>(key: string): T | null => {
    try {
      return JSON.parse(storage.getItem(key) ?? "null") as T | null;
    } catch {
      return null;
    }
  };
  const waiting = () => read<Request[]>(WAITING) ?? [];
  const keep = (next: readonly Request[]) => {
    if (next.length === 0) storage.removeItem(WAITING);
    else storage.setItem(WAITING, JSON.stringify(next));
  };
  /** The server did not take one: the others are left until the app is opened again. */
  let held = false;
  let sending: Promise<void> | null = null;
  const paused = () => {
    const until = read<number>(WAIT) ?? 0;
    // A clock that went back does not hold them for longer than the pause.
    return now() < until && until - now() <= PAUSE;
  };

  /** Whether it is done with: taken, or refused for good. */
  async function leaves(request: Request): Promise<boolean> {
    try {
      const { status } = await post("movement", request);
      if ((status >= 200 && status < 300) || status === 400) return true;
      if (status === 429 || status === 424) storage.setItem(WAIT, JSON.stringify(now() + PAUSE));
      held = true;
    } catch (error) {
      const problem = error instanceof HomelabError ? error.problem : null;
      held = problem !== "offline" && problem !== "signed-out";
    }
    return false;
  }

  async function sendAll() {
    for (let next = waiting()[0]; next && account.get().state === "signed-in"; next = waiting()[0]) {
      if (!(await leaves(next))) return;
      const { id } = next;
      keep(waiting().filter((other) => other.id !== id));
    }
  }

  /** Sends those that wait. `opening`: the app is opened, or comes back to the front. Nothing else tries again after a no. */
  async function flush(opening = false) {
    if (opening) held = false;
    if (held || paused()) return;
    // Begun a moment later, once `sending` says so: one that is added meanwhile joins it rather than sending all twice.
    sending ??= Promise.resolve()
      .then(sendAll)
      .finally(() => {
        sending = null;
      });
    await sending;
  }

  return {
    flush,

    /** After they are saved. Never fails, and is not waited for: the page does not depend on it. */
    ask(added: readonly Movement[]) {
      if (added.length === 0) return;
      try {
        keep([...waiting(), ...added.map(({ id, name, isLift }) => ({ id, name, lift: isLift }))]);
      } catch {
        return; // no room left: the movement is saved, which is what counts
      }
      void flush().catch(() => {});
    },

    forget() {
      storage.removeItem(WAITING);
      storage.removeItem(WAIT);
    },
  };
}
