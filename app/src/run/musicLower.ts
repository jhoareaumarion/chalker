import { Capacitor, registerPlugin } from "@capacitor/core";

const music = registerPlugin<{ forBeep(): Promise<void> }>("MusicLower");

/** The music of another app goes lower for a beep, and stays low until the next one of a countdown (MusicLower.java). */
export function lowerMusic() {
  if (Capacitor.isNativePlatform()) void music.forBeep().catch(() => {});
}
