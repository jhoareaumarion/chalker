import { App } from "@capacitor/app";
import { Capacitor } from "@capacitor/core";
import { back, backStaysInside } from "./navigation";

/**
 * The back button and the back gesture of Android come to the app as long as there is something to go back to. On
 * Accueil they are left to Android, which shows the home screen behind during the gesture and keeps the app open.
 */
export function followBack() {
  if (!Capacitor.isNativePlatform()) return;
  let ours = false; // disableBackButtonHandler, in capacitor.config.json
  const tell = () => {
    if (ours === backStaysInside.get()) return;
    ours = !ours;
    void App.toggleBackButtonHandler({ enabled: ours });
  };
  void App.addListener("backButton", back);
  backStaysInside.subscribe(tell);
  tell();
}
