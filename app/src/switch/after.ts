import type { Session } from "../rules/session";
import { readLastCopy } from "../site-copy/copying";
import type { Database } from "../storage/database";
import { type SiteSwitch, sessions } from "../storage/tables";
import { store } from "../store";
import type { Site } from "./site";
import { readSwitch } from "./switching";

// What the app still says of the site once it is the logbook (10 and 15 of passer-a-l-appli-ecrans.html).

/** The passage that is over and stands: the app is the logbook. */
export const isSwitched = (row: SiteSwitch | null | undefined, site: Site | null): row is SiteSwitch =>
  row != null && row.switchedAt !== null && !isUndone(row, site);

/** The one of this logbook, that the site has undone. */
export const isUndone = (row: SiteSwitch | null | undefined, site: Site | null) =>
  row?.switchedAt != null && site?.undone?.switchedAt === row.switchedAt;

/** What was noted here and is not on the site: done or corrected since the copy that this logbook has of it. */
export interface NotThere {
  readonly sessions: readonly Session[];
  /** The date of that copy; null for a logbook that never came from the site. */
  readonly since: string | null;
}

export async function readNotThere(data: Database): Promise<NotThere> {
  const row = await readSwitch(data);
  // A logbook of the phone that was kept has the date of its former copy, or none.
  const since = row?.kept === "site" ? row.copiedAt : ((await readLastCopy(data))?.copiedAt ?? null);
  const noted = await data.all(sessions, "is_planned = 0 and (created_at > ?1 or updated_at > ?1)", since ?? "");
  const at = ({ performedOn, performedAt, createdAt }: Session) => `${performedOn} ${performedAt} ${createdAt}`;
  return { sessions: [...noted].sort((a, b) => (at(a) < at(b) ? -1 : 1)), since };
}

export const readSwitched = (data: Database) => readSwitch(data);

/** What was said once on Accueil: the instant that it was about. */
const seenStore = (key: string) => {
  const state = store(0);
  return {
    get: state.get,
    subscribe: state.subscribe,
    is: (instant: string) => localStorage.getItem(key) === instant,
    see(instant: string) {
      localStorage.setItem(key, instant);
      state.set(state.get() + 1);
    },
    forget: () => localStorage.removeItem(key),
  };
};

export const deletionSeen = seenStore("site-deletion-seen");
export const undoneSeen = seenStore("site-switch-undone-seen");
