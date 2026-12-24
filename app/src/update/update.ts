import { Capacitor } from "@capacitor/core";
import { isOnScreen } from "../onScreen";
import { sessionInProgress } from "../sessionInProgress";
import { googlePlay } from "./googlePlay";
import { updateOffer } from "./offer";

const KEY = "update-put-off";

/** The offer of the app. */
export const update = updateOffer(googlePlay, {
  read: () => localStorage.getItem(KEY),
  write: (day) => localStorage.setItem(KEY, day),
});

/** Asks Google Play when the app opens, when it comes back to the front and after a session, never during one. */
export function followUpdates() {
  if (!Capacitor.isNativePlatform()) return;
  const ask = () => {
    if (isOnScreen() && !sessionInProgress.get()) void update.refresh();
  };
  void googlePlay.addListener("progress", update.progress);
  document.addEventListener("visibilitychange", ask);
  sessionInProgress.subscribe(ask);
  ask();
}
