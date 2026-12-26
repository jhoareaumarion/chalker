import { Capacitor } from "@capacitor/core";
import { account, apiFetch, HomelabError, post } from "../account/account";
import { backing } from "../backup/automatically";
import { isOnScreen } from "../onScreen";
import { readLastCopy } from "../site-copy/copying";
import { copyCatalogues, copyTurn, siteSource } from "../site-copy/site-copy";
import { androidSqlite } from "../storage/android";
import { database } from "../storage/storage";
import { deletionSeen, undoneSeen } from "./after";
import { welcomeNewMember } from "./new-member";
import { offerPutOff } from "./offer";
import { readSwitch, switching } from "./switching";
import { whereIsIt } from "./where";

const KEY = "site-of-the-logbook";

async function me(): Promise<unknown> {
  const response = await apiFetch("/api/v1/me");
  if (!response.ok) throw new HomelabError("unavailable");
  return response.json().catch((error: unknown) => {
    throw error instanceof HomelabError ? error : new HomelabError("unavailable");
  });
}

const signedIn = () => {
  const now = account.get();
  return now.state === "signed-in" ? now.name : null;
};

/** Where the logbook is, as the site last said it: `useStore(where)`. */
export const where = whereIsIt(me, signedIn, {
  read: () => localStorage.getItem(KEY),
  write: (text) => localStorage.setItem(KEY, text),
  forget: () => localStorage.removeItem(KEY),
});

const ASKED = "site-switch-asked";

const asked = {
  read: (): readonly string[] => {
    try {
      const kept: unknown = JSON.parse(localStorage.getItem(ASKED) ?? "[]");
      return Array.isArray(kept) ? kept.map(String) : [];
    } catch {
      return [];
    }
  },
  add(id: string) {
    localStorage.setItem(ASKED, JSON.stringify([...new Set([...this.read(), id])]));
  },
};

/** The passage from the site to the app: `useStore(appSwitch.copy)`, `useStore(appSwitch.asking)`. */
export const appSwitch = switching({
  source: siteSource,
  sqlite: androidSqlite,
  data: database,
  catalogues: copyCatalogues,
  turn: copyTurn,
  where,
  post,
  asked,
  backing,
});

/** « Activer les sauvegardes », once signed in: false when they would be refused. */
export const canBackUp = () =>
  welcomeNewMember(where, post, async () => {
    const data = await database();
    return (await readLastCopy(data)) !== null || (await readSwitch(data)) !== null;
  });

/** Everything is erased (#1112): what the site said goes too, and what was seen of it. */
export const forgetSwitch = () => {
  where.forget();
  deletionSeen.forget();
  undoneSeen.forget();
  offerPutOff.forget();
  localStorage.removeItem(ASKED);
};

/** Once, when the app opens: a switch whose answer was lost is looked up, and where the logbook is, now and then. */
export function followSwitch() {
  if (!Capacitor.isNativePlatform()) return;
  const resume = () => void appSwitch.resume().catch(() => {}); // the storage says its own problems
  let known: string | null = null;
  const follow = () => {
    const name = signedIn();
    if (name === known) return;
    known = name;
    if (name === null) return;
    where.open();
    void where.refresh();
    resume();
  };
  account.subscribe(follow);
  follow();
  document.addEventListener("visibilitychange", () => {
    if (!isOnScreen() || signedIn() === null) return;
    void where.refresh();
    resume();
  });
}
