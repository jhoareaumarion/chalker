/**
 * Whether the athlete sees the app. Not `document.visibilityState` alone: a press on the notification of a run wakes the
 * page for a moment with the phone locked, and it is then told that it is visible (RunTimer.java, #1122).
 */
export const isOnScreen = (): boolean => document.visibilityState === "visible" && (screen()?.isInFront() ?? true);

const screen = () => (globalThis as { ChalkerScreen?: { isInFront(): boolean } }).ChalkerScreen;
