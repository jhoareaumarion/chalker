import { Capacitor } from "@capacitor/core";
import { account, post } from "../account/account";
import { isOnScreen } from "../onScreen";
import { movementQueue } from "./movements";
import { reportQueue } from "./queue";

/** Those of the app: `useStore(reports.waiting)`. */
export const reports = reportQueue({ post, account });

/** The movements the athlete adds, asked for by themselves: `addedMovements.ask(movements)` once they are saved. */
export const addedMovements = movementQueue({ post, account });

/**
 * Sends what waits when the app opens, comes back to the front, finds the network again, and after a sign-in. Never on a
 * timer.
 */
export function followReports() {
  if (!Capacitor.isNativePlatform()) return;
  const flush = (opening: boolean) => {
    if (!isOnScreen()) return;
    void reports.flush(opening).catch(() => {});
    void addedMovements.flush(opening).catch(() => {});
  };
  document.addEventListener("visibilitychange", () => flush(true));
  addEventListener("online", () => flush(false));
  account.subscribe(() => flush(false));
  flush(true);
}
