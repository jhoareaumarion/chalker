import { store } from "../store";
import type { Phone, Posted, PostTo, Problem, SignedIn } from "./phone";

/** "opening" until the phone has said who is signed in. `name` is the address of the account. */
export type Account = { state: "opening" } | { state: "signed-out" } | { state: "signed-in"; name: string };

/** How a sign-in ended. After "refused", the account `name` is not in the group, and nobody is signed in. */
export type SignInEnd =
  | { end: "signed-in" }
  | { end: "left" }
  | { end: "refused"; name: string }
  | { end: "offline" }
  | { end: "unavailable" };

const problems: readonly string[] = [
  "offline",
  "signed-out",
  "not-member",
  "unknown-athlete",
  "unavailable",
] satisfies Problem[];

/**
 * Why Chalker did not answer:
 * - "offline": no network, or cut on the way;
 * - "signed-out": nobody is signed in, or the sign-in has ended; `account` says so too;
 * - "not-member": the account is not in the group;
 * - "unknown-athlete": the account has no logbook on the site;
 * - "unavailable": the site or the sign-in service does not answer as it should. Trying later may do.
 */
export class HomelabError extends Error {
  override name = "HomelabError";
  readonly problem: Problem;
  constructor(problem: Problem) {
    super(problem);
    this.problem = problem;
  }
}

/** What the phone refuses with has a code; anything else is not the athlete's doing, nor the network's. */
function explained(error: unknown): HomelabError {
  const code = (error as { code?: unknown } | undefined)?.code;
  return new HomelabError(typeof code === "string" && problems.includes(code) ? (code as Problem) : "unavailable");
}

export function homelab(phone: Phone) {
  const account = store<Account>({ state: "opening" });
  const show = ({ name }: SignedIn) => {
    const now = account.get();
    if (name === undefined) {
      if (now.state !== "signed-out") account.set({ state: "signed-out" });
    } else if (now.state !== "signed-in" || now.name !== name) account.set({ state: "signed-in", name });
  };
  let ids = 0;

  return {
    account: { get: account.get, subscribe: account.subscribe },

    async open() {
      let told = false;
      await phone.addListener("changed", (signedIn) => {
        told = true;
        show(signedIn);
      });
      const signedIn = await phone.open();
      if (!told) show(signedIn);
    },

    async signIn({ another = false } = {}): Promise<SignInEnd> {
      try {
        const { result, name = "" } = await phone.signIn({ another });
        return result === "refused" ? { end: "refused", name } : { end: result };
      } catch (error) {
        return { end: explained(error).problem === "offline" ? "offline" : "unavailable" };
      }
    },

    signOut: () => phone.signOut(),

    /**
     * Sends a value to Chalker as the athlete who is signed in. Fails with a HomelabError; any other answer than those is
     * given, with its status. An answer that is lost is "offline", though Chalker may have done what it was asked.
     */
    async post(to: PostTo, value: unknown): Promise<Posted> {
      try {
        return await phone.post({ to, body: JSON.stringify(value) });
      } catch (error) {
        throw explained(error);
      }
    },

    async apiFetch(path: string, { signal }: { signal?: AbortSignal | undefined } = {}): Promise<Response> {
      signal?.throwIfAborted();
      const id = ++ids;
      let over = false;
      let stopped: (() => void) | undefined;
      const end = () => {
        over = true;
        if (stopped) signal?.removeEventListener("abort", stopped);
      };
      const close = () => {
        if (over) return;
        end();
        phone.close({ id }).catch(() => {});
      };
      /** What the phone answers, or the reason of the signal as soon as it is given. */
      const orStopped = <Value>(answer: Promise<Value>): Promise<Value> =>
        new Promise((resolve, reject) => {
          stopped = () => {
            close();
            reject(signal?.reason);
          };
          signal?.addEventListener("abort", stopped, { once: true });
          answer.then(resolve, (error) => {
            if (!over) end();
            reject(explained(error));
          });
        });

      const { status, type } = await orStopped(phone.request({ id, path }));
      if (stopped) signal?.removeEventListener("abort", stopped);

      const body = new ReadableStream<Uint8Array<ArrayBuffer>>(
        {
          start(controller) {
            stopped = () => {
              close();
              controller.error(signal?.reason);
            };
            if (signal?.aborted) stopped();
            else signal?.addEventListener("abort", stopped, { once: true });
          },
          async pull(controller) {
            try {
              const { piece } = await phone.read({ id });
              if (over) return;
              if (piece === undefined) {
                end();
                controller.close();
              } else controller.enqueue(bytes(piece));
            } catch (error) {
              if (over) return;
              end();
              controller.error(explained(error));
            }
          },
          cancel: close,
        },
        { highWaterMark: 0 }, // nothing is read before it is asked for
      );
      return new Response(body, { status, headers: { "content-type": type } });
    },
  };
}

function bytes(base64: string): Uint8Array<ArrayBuffer> {
  const text = atob(base64);
  const all = new Uint8Array(text.length);
  for (let at = 0; at < text.length; at++) all[at] = text.charCodeAt(at);
  return all;
}
