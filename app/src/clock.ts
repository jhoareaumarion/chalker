import { useSyncExternalStore } from "react";
import type { Day } from "./rules/days";
import { localTime } from "./rules/local-time";

// The clock of the phone and its time zone. `new Date()` is its only source, so that a test fixes the day by fixing it:
// `vi.setSystemTime` in a unit test, `page.clock` in a browser (docs/how-to/add-a-screen-to-the-app.md).

/** The time zone of the phone, « Europe/Paris »: a journey changes it. */
export const timeZone = () => Intl.DateTimeFormat().resolvedOptions().timeZone;

/** The day and the time, "18:30:00", in the time zone of the phone. */
export const localNow = () => localTime(new Date(), timeZone());

/** The day and the time of an instant, in the time zone of the phone. */
export const localOf = (instant: string) => localTime(new Date(instant), timeZone());

/** The day it is on the phone. In a component, `useToday`. */
export const today = (): Day => localNow().day;

/** The day it is, and the next one when midnight passes with the app open: give it to the reader as a parameter. */
export const useToday = (): Day => useSyncExternalStore(followDay, today, today);

/** At midnight, and when the app comes back to the front: a phone asleep stops the timers, and may have travelled. */
function followDay(listener: () => void) {
  let timer: ReturnType<typeof setTimeout>;
  const wait = () => {
    const now = new Date();
    const midnight = new Date(now.getFullYear(), now.getMonth(), now.getDate() + 1);
    timer = setTimeout(look, midnight.getTime() - now.getTime());
  };
  const look = () => {
    clearTimeout(timer);
    listener();
    wait();
  };
  wait();
  document.addEventListener("visibilitychange", look);
  return () => {
    clearTimeout(timer);
    document.removeEventListener("visibilitychange", look);
  };
}
