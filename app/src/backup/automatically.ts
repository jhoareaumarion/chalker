import { Capacitor } from "@capacitor/core";
import { account } from "../account/account";
import { isOnScreen } from "../onScreen";
import { database } from "../storage/storage";
import { automaticBackups } from "./automatic";
import { phone } from "./phone";

const KEY = "backup-warning-put-off";

/** Those of the app: `useStore(backing)`. */
export const backing = automaticBackups(phone, database, {
  read: () => localStorage.getItem(KEY),
  write: (day) => localStorage.setItem(KEY, day),
  forget: () => localStorage.removeItem(KEY),
});

/** Once, when the app opens. */
export function followBackups() {
  if (!Capacitor.isNativePlatform()) return;
  backing.open(account).catch(() => {});
  document.addEventListener("visibilitychange", () => {
    if (isOnScreen()) void backing.refresh();
  });
}
