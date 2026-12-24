import { Capacitor } from "@capacitor/core";
import { restart } from "./navigation";
import { leaveCards } from "./run/phone";
import { runToReopen } from "./run/reopen";
import { forgetArrival } from "./screens/start/draft";
import { sessionInProgress } from "./sessionInProgress";
import { storageProblem } from "./storage/problem";
import { database, hasLogbook } from "./storage/storage";
import { store } from "./store";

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
    // The arrival may have been left in the middle for a copy of the site, and the app stopped at the end of it.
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
