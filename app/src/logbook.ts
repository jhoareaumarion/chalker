import { Capacitor } from "@capacitor/core";
import { restart } from "./navigation";
import { storageProblem } from "./storage/problem";
import { hasLogbook } from "./storage/storage";
import { store } from "./store";

/**
 * Whether there is a logbook on this phone; null until the data is open. Without one, the app has only the screen that
 * begins it. In a browser, `npm run dev` alone, the app is shown as if there were.
 */
export const logbook = store<boolean | null>(Capacitor.isNativePlatform() ? null : true);

/** Where one is begun, copied or restored. */
export const START = "/start";

/** There is one now: the app opens on `others`, over Accueil. */
export function logbookBegun(...others: readonly string[]) {
  logbook.set(true);
  restart("/", ...others);
}

/** Opens the data with the app, so that a problem is said at once. */
export async function followLogbook() {
  if (!Capacitor.isNativePlatform()) return;
  try {
    const has = await hasLogbook();
    if (!has) restart(START);
    logbook.set(has);
  } catch {
    // Said already when the data could not be opened; not when it was open and could not be read.
    if (storageProblem.get() === null) storageProblem.set("other");
  }
}
