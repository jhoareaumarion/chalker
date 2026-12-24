import { useEffect } from "react";
import { isOnScreen } from "../../onScreen";

/** The phone does not go to sleep in the middle: Android would soon cut the network. */
export function useScreenOn() {
  useEffect(() => {
    let copying = true;
    let held: WakeLockSentinel | undefined;
    const hold = async () => {
      if (!isOnScreen()) return;
      // Refused with a low battery, and absent from an old WebView: the athlete keeps the screen on.
      const lock = await navigator.wakeLock?.request("screen").catch(() => undefined);
      if (!copying) return void lock?.release();
      held = lock;
    };
    void hold();
    // Android takes it back when the athlete leaves the app.
    document.addEventListener("visibilitychange", hold);
    return () => {
      copying = false;
      document.removeEventListener("visibilitychange", hold);
      void held?.release();
    };
  }, []);
}
