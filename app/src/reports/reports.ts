import { Capacitor } from "@capacitor/core";
import { account, post } from "../account/account";
import { isOnScreen } from "../onScreen";
import { reportQueue } from "./queue";

/** Those of the app: `useStore(reports.waiting)`. */
export const reports = reportQueue({ post, account });

/**
 * Sends what waits when the app opens, comes back to the front, finds the network again, and after a sign-in. Never on a
 * timer.
 */
export function followReports() {
  if (!Capacitor.isNativePlatform()) return;
  const flush = (opening: boolean) => {
    if (isOnScreen()) void reports.flush(opening).catch(() => {});
  };
  document.addEventListener("visibilitychange", () => flush(true));
  addEventListener("online", () => flush(false));
  account.subscribe(() => flush(false));
  flush(true);
}
