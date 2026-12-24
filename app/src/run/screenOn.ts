import { Capacitor, registerPlugin } from "@capacitor/core";

const screen = registerPlugin<{ keepOn(options: { on: boolean }): Promise<void> }>("ScreenOn");

/** Keeps the screen on, or lets it go off again (ScreenOn.java). Without it, the run goes on all the same. */
export function keepScreenOn(on: boolean) {
  if (Capacitor.isNativePlatform()) void screen.keepOn({ on }).catch(() => {});
}
