import { Capacitor } from "@capacitor/core";
import { closeOthers, places, restart } from "./navigation";
import { leaveCards } from "./run/phone";
import { runToReopen } from "./run/reopen";
import { forgetArrival, keepArrival, readArrival } from "./screens/start/draft";
import { sessionInProgress } from "./sessionInProgress";
import type { Logbook } from "./storage/database";
import { IMPORTED, RESTORED } from "./storage/open";
import { storageProblem } from "./storage/problem";
import { database, hasLogbook } from "./storage/storage";
import { store } from "./store";
import { readSwitch } from "./switch/switching";

/**
 * Whether there is a logbook on this phone; null until the data is open. Without one, the app has only the screen that
 * begins it. In a browser, `npm run dev` alone, the app is shown as if there were.
 */
export const logbook = store<boolean | null>(Capacitor.isNativePlatform() ? null : true);

/** Where one is begun, copied or restored. */
export const START = "/start";

/** The athlete has just erased everything: the first arrival says it. */
export const erased = store(false);

/** There is one now: the app opens on `others`, over Accueil. */
export function logbookBegun(...others: readonly string[]) {
  forgetArrival();
  logbook.set(true);
  erased.set(false);
  restart("/", ...others);
}

/** « Commencer un nouveau carnet », from a page that is over the first arrival: its level is next. */
export function beginNew() {
  keepArrival({ ...readArrival(), screen: "level" });
  restart(START);
}

/**
 * Back to the first arrival, as on a phone that was never used (#1112): call it once the data is erased, all of it, or
 * the next opening finds a logbook again.
 */
export function startAgain() {
  forgetArrival();
  erased.set(true);
  logbook.set(false);
  restart(START);
}

/** The page that puts a logbook in place, by the database aside that it comes from. */
const ways: Readonly<Record<string, string>> = { [IMPORTED]: "/import", [RESTORED]: "/restore" };

/**
 * Another logbook was put in place, wherever the athlete was: the copy of the site goes on when its page is left. All
 * that was open of the former one closes, a run with its notification and its sounds, a session half typed. The page
 * that did it says how it ended.
 */
export function closeFormer({ from }: Logbook) {
  const by = from === null ? undefined : ways[from];
  // The switch takes the site by the same way as the import.
  const way = by === "/import" && places.get().some(({ address }) => address === "/switch") ? "/switch" : by;
  if (!way || logbook.get() !== true) return; // the first arrival has nothing open
  if (places.get().at(-1)?.address === way) closeOthers();
  else restart("/", way);
}

/** Back to the run that was going on when the app was stopped (#1121). The app opens on Accueil when this fails. */
async function reopenRun() {
  try {
    const id = await runToReopen(await database(), Date.now());
    if (id === null) return leaveCards();
    sessionInProgress.set(id);
    restart("/", `/sessions/${id}`, `/sessions/${id}/run`);
  } catch {
    // Accueil leads to it.
  }
}

/** Opens the data with the app, so that a problem is said at once. */
export async function followLogbook() {
  if (!Capacitor.isNativePlatform()) return;
  try {
    const has = await hasLogbook();
    const data = await database();
    data.logbook.subscribe(() => closeFormer(data.logbook.get()));
    // The arrival may have been left in the middle for a copy of the site, and the app stopped at the end of it.
    const passage = has ? await readSwitch(data) : null;
    if (passage?.first && passage.switchedAt === null) {
      // The site is still the logbook: what was copied waits for the switch, and nothing is noted in it.
      if (readArrival().screen === "tiles") keepArrival({ ...readArrival(), screen: "choice" });
      leaveCards();
      restart(START, "/switch");
      return logbook.set(false);
    }
    if (has) {
      forgetArrival();
      await reopenRun();
    } else {
      leaveCards();
      restart(START);
    }
    logbook.set(has);
  } catch {
    // Said already when the data could not be opened; not when it was open and could not be read.
    if (storageProblem.get() === null) storageProblem.set("other");
  }
}
