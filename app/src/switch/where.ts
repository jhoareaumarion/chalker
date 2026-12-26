import type { HomelabError } from "../account/homelab";
import { store } from "../store";
import { type Site, siteIn } from "./site";

/** What the site last said to an account. */
export interface Said {
  readonly account: string;
  readonly site: Site;
  /** When it was asked, by the clock of the phone. */
  readonly at: string;
}

export interface Keeps {
  read(): string | null;
  write(text: string): void;
  forget(): void;
}

/** Asked again when the app comes back after this long. */
const OLD_MS = 60 * 60 * 1000;

/**
 * Where the logbook is, for the screens: the last answer of the site, kept for an opening without a network. It may be
 * lost, and asked again. No step of the switch relies on it: each asks first.
 */
export function whereIsIt(
  /** The body of /api/v1/me. Fails with a HomelabError. */
  me: () => Promise<unknown>,
  account: () => string | null,
  keeps: Keeps,
  now: () => Date = () => new Date(),
) {
  const state = store<Said | null>(null);

  function show(next: Said | null) {
    state.set(next);
    if (next === null) keeps.forget();
    else keeps.write(JSON.stringify(next));
  }

  const said = (site: Site | null, name: string) => {
    if (account() !== name) return; // another one signed in meanwhile
    show(site && { account: name, site, at: now().toISOString() });
  };

  async function ask(): Promise<Site | null> {
    const name = account();
    const site = siteIn(await me());
    if (name !== null) said(site, name);
    return site;
  }

  return {
    get: state.get,
    subscribe: state.subscribe,
    /** Asks the site now. Null from one that does not know the switch. Fails with a HomelabError. */
    ask,

    /** What another answer of the site said. */
    told(site: Site) {
      const name = account();
      if (name !== null) said(site, name);
    },

    /** At the opening, on a return and after a sign-in: asks when the answer is old, or of another account. */
    async refresh(): Promise<void> {
      const name = account();
      if (name === null) return;
      const last = state.get();
      const age = last?.account === name ? now().getTime() - Date.parse(last.at) : Number.POSITIVE_INFINITY;
      // An answer from the future: the clock was changed.
      if (age >= 0 && age < OLD_MS) return;
      if (last && last.account !== name) state.set(null);
      await ask().catch((_: HomelabError) => {}); // what was said stays
    },

    /** What was kept, once the account is known. */
    open() {
      const name = account();
      try {
        const kept = JSON.parse(keeps.read() ?? "null") as Partial<Said> | null;
        const site = siteIn({ site: kept?.site });
        if (site && kept?.account && kept.account === name) state.set({ account: name, site, at: String(kept.at) });
      } catch {
        // asked again
      }
    },

    /** Everything is erased, or the account goes. */
    forget: () => show(null),
  };
}

export type Where = ReturnType<typeof whereIsIt>;
