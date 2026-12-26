import { Capacitor } from "@capacitor/core";
import { today } from "../clock";
import { logbook } from "../logbook";
import { isOnScreen } from "../onScreen";
import { sessionInProgress } from "../sessionInProgress";
import { database } from "../storage/storage";
import { peppyConnection } from "./peppy";
import { peppyPhone } from "./phone";

/** That of the app: `useStore(peppy)`. */
export const peppy = peppyConnection({ database, phone: peppyPhone, today });

/** For the erasing of everything. Fails when the phone could not. */
export const forgetPeppy = async () => {
  if (Capacitor.isNativePlatform()) await peppy.forget();
};

/**
 * Reads the calendar when the app opens, when it comes back to the front, and once another logbook is put in place, which
 * comes without bookings. Not during a session being done, nor with the app closed.
 */
export function followPeppy() {
  if (!Capacitor.isNativePlatform()) return;
  const read = () => {
    if (logbook.get() === true && isOnScreen() && sessionInProgress.get() === null) void peppy.read();
  };
  void peppy.open().then(read);
  logbook.subscribe(read);
  document.addEventListener("visibilitychange", read);
  void database().then(
    (data) => data.logbook.subscribe(read),
    () => {}, // said already
  );
}
