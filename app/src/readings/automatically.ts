import { Capacitor } from "@capacitor/core";
import { account } from "../account/account";
import { timeZone } from "../clock";
import { askBrand, connect, connections, disconnect, interrupted } from "../connections/connections";
import { logbook } from "../logbook";
import { open, restart } from "../navigation";
import { isOnScreen } from "../onScreen";
import { sessionInProgress } from "../sessionInProgress";
import { database } from "../storage/storage";
import { automaticReadings } from "./automatic";
import { forgetPutOff } from "./put-off";

/** Those of the app: `useStore(readings)`. */
export const readings = automaticReadings({
  database,
  connections,
  connect,
  ask: askBrand,
  disconnect,
  zone: timeZone,
});

/** Accueil is drawn first: a reading shares the database with the pages. */
const AFTER_THE_OPENING = 1500;

/**
 * Reads when the app opens, when it comes back to the front, when the network does, and after a sign-in to Chalker that
 * a paused brand waits for. Not during a session being done, nor with the app closed.
 */
export function followReadings() {
  if (!Capacitor.isNativePlatform()) return;
  let opened = false;
  const read = () => {
    if (opened && isOnScreen() && sessionInProgress.get() === null) void readings.all().catch(() => {});
  };
  let known = logbook.get();
  let timer: ReturnType<typeof setTimeout> | undefined;
  /** The page of a brand that Android had stopped the app behind has given its end. */
  const goOn = () => {
    const end = interrupted.get();
    if (!end || logbook.get() !== true) return;
    const page = `/profile/apps/${end.brand}`;
    if (end.end === "connected") {
      interrupted.set(null);
      void readings.connected(end.brand).catch(() => {});
    }
    const address = end.end === "connected" ? page : `${page}/connect`;
    // Over the session being done, which stays.
    if (sessionInProgress.get()) open(address);
    else restart("/", "/profile", address);
  };
  const look = () => {
    const now = logbook.get();
    if (now === known && timer !== undefined) return;
    known = now;
    clearTimeout(timer);
    if (now === false) {
      opened = false;
      readings.forget();
      forgetPutOff();
    }
    if (now !== true) return;
    goOn();
    timer = setTimeout(() => {
      opened = true;
      read();
    }, AFTER_THE_OPENING);
  };
  look();
  logbook.subscribe(look);
  interrupted.subscribe(goOn);
  document.addEventListener("visibilitychange", read);
  addEventListener("online", read);
  void database().then(
    (data) =>
      data.logbook.subscribe(() => {
        readings.forget();
        read();
      }),
    () => {}, // said already
  );
  let signedIn = account.get().state;
  account.subscribe(() => {
    const before = signedIn;
    signedIn = account.get().state;
    if (signedIn === "signed-in" && before === "signed-out") read();
  });
}
