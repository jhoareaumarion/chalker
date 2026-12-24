import { Capacitor, type PluginListenerHandle, registerPlugin } from "@capacitor/core";
import { type CardPress, channels, lateText, type RunCards } from "./cards";

/** A button of the notification, with the card it was on and when it was pressed, in ms since 1970. */
export interface CardPressed {
  /** The session. */
  readonly run: string;
  readonly key: string;
  readonly press: CardPress;
  readonly at: number;
  /** Greater than that of the press before. */
  readonly id: number;
}

/** Whether Android shows the notifications of Chalker. */
export interface NotificationState {
  readonly allowed: boolean;
  /** The athlete has not answered yet, on an Android that asks. */
  readonly toAsk: boolean;
}

interface Shown extends RunCards {
  readonly run: string;
  /** Shows the notification again when it was swiped away. */
  readonly again: boolean;
  readonly channels: typeof channels;
  readonly late: string;
}

/** RunTimer.java. */
const phone = registerPlugin<{
  /** Refused when Android does not let the service start. */
  show(shown: Shown): Promise<void>;
  leave(): Promise<void>;
  /** The session whose cards the service shows; null without a service. */
  current(): Promise<{ run: string | null }>;
  notifications(): Promise<NotificationState>;
  /** Asks, or opens the settings of Android when it no longer lets the app ask. */
  askNotifications(): Promise<NotificationState>;
  /** « Continuer sans notification ». */
  goWithout(): Promise<void>;
  /** The page has done what was pressed: it may sleep again. */
  answered(press: { id: number }): Promise<void>;
  addListener(event: "pressed", listener: (pressed: CardPressed) => void): Promise<PluginListenerHandle>;
}>("RunTimer");

const isPhone = () => Capacitor.isNativePlatform();

/** Whether the phone plays the cards, and so rings when the app is not on screen. */
export const showCards = (run: string, cards: RunCards, again: boolean): Promise<boolean> =>
  isPhone()
    ? phone.show({ run, again, channels, late: lateText, ...cards }).then(
        () => true,
        () => false,
      )
    : Promise.resolve(false);

/** No run is open any more: neither its notification nor its service stays. */
export function leaveCards() {
  if (isPhone()) void phone.leave().catch(() => {});
}

/** Whether the phone went on with this run while the page was not there: Android had not stopped the app. */
export async function isFollowed(run: string): Promise<boolean> {
  if (!isPhone()) return false;
  return phone.current().then(
    (current) => current.run === run,
    () => false,
  );
}

let lastPress = 0;

/** Each press once: the phone tells it again when it had no answer. */
export function onCardPressed(listener: (pressed: CardPressed) => void): () => void {
  if (!isPhone()) return () => {};
  const handle = phone.addListener("pressed", (pressed) => {
    if (pressed.id > lastPress) {
      lastPress = pressed.id;
      listener(pressed);
    }
    void phone.answered({ id: pressed.id }).catch(() => {});
  });
  return () => void handle.then((own) => own.remove()).catch(() => {});
}

/** Null where there are no notifications, in a browser. */
const answered = (asked: () => Promise<NotificationState>): Promise<NotificationState | null> =>
  isPhone() ? asked().catch(() => null) : Promise.resolve(null);

export const notifications = {
  state: () => answered(() => phone.notifications()),
  ask: () => answered(() => phone.askNotifications()),
  goWithout: () => void (isPhone() && phone.goWithout().catch(() => {})),
};
