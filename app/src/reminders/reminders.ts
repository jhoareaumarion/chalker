import { Capacitor } from "@capacitor/core";
import { logbook } from "../logbook";
import { open, restart } from "../navigation";
import { isOnScreen } from "../onScreen";
import { readingWarnings } from "../readings/warnings";
import { bookingAt } from "../rules/bookings";
import { sessionInProgress } from "../sessionInProgress";
import type { Database } from "../storage/database";
import { database } from "../storage/storage";
import { bookings } from "../storage/tables";
import { store } from "../store";
import { type Plan, reminderList } from "./list";
import { phone, type ReminderState } from "./phone";
import { texts } from "./texts";

/** null until the phone has said, and where there is no phone. */
export const reminderState = store<ReminderState | null>(null);

/** The plans alone, without their parts. */
const plans = {
  async read(query: (sql: string, values: readonly never[]) => Promise<readonly Record<string, unknown>[]>) {
    const rows = await query("select id, performed_on, performed_at from sessions where is_planned = 1", []);
    return rows.map(
      (row): Plan => ({
        id: String(row.id),
        performedOn: String(row.performed_on),
        performedAt: String(row.performed_at),
      }),
    );
  },
};

/** Gives the phone the reminders of what the database holds now. The session being done is not reminded of itself. */
export async function giveReminders(data: Database) {
  const classes = await data.all(bookings, "not_going = 0");
  const planned = (await data.all(plans)).map((plan) => ({
    ...plan,
    booked: bookingAt(classes, plan.performedOn, plan.performedAt) !== null,
  }));
  await phone.set(reminderList(planned, sessionInProgress.get(), await readingWarnings(data)));
}

/** Again once Android was asked somewhere else: the notification of a run asks for the same permission. */
export const readState = async () => reminderState.set((await phone.state()).state);

export async function turnRemindersOn() {
  reminderState.set((await phone.turnOn({ channel: texts("Channel") })).state);
}

export async function turnRemindersOff() {
  reminderState.set((await phone.turnOff()).state);
}

/** For erasing everything: the phone keeps no reminder and shows none, and they are off. */
export async function forgetReminders() {
  if (!Capacitor.isNativePlatform()) return;
  reminderState.set((await phone.forget()).state);
}

/** A notification as a reminder, whose tap opens Profil. */
export const testReminders = () =>
  phone.test({ title: texts("Push.Test.Title"), body: texts("Push.Test.Body"), address: "/profile" });

/** Any application can start the app with an address: only those of a notification are followed. */
const ADDRESS = /^\/(profile(\/apps\/[a-z]+)?|sessions\/[0-9a-zA-Z-]+(\/edit)?)$/;

/** A tap on a notification: its page, with Accueil behind it. */
export function openReminder(address: string) {
  if (!ADDRESS.test(address) || logbook.get() === false) return;
  // Over the session being done, which stays.
  if (sessionInProgress.get()) open(address);
  else restart("/", address);
}

/**
 * Keeps the reminders of the phone as the data says: after every write (`changes`, which does not count what is typed in
 * a draft), when a run begins or is left, when the app comes back to the front, and when it opens. A boot, an update or
 * a change of clock are for the phone alone, which keeps the list.
 */
export function followReminders() {
  if (!Capacitor.isNativePlatform()) return;
  phone.addListener("opened", ({ address }) => openReminder(address)).catch(() => {});
  let last: Promise<unknown> = Promise.resolve();
  let waiting = false;
  // A phone that fails here is tried again at the next change.
  const give = () => {
    // Not before the opening has said whether a run goes on (logbook.ts).
    if (waiting || logbook.get() === null) return;
    waiting = true;
    last = last.then(async () => {
      waiting = false;
      await giveReminders(await database()).catch(() => {});
    });
  };
  const look = () => {
    if (!isOnScreen()) return;
    give();
    void readState().catch(() => {});
  };
  look();
  logbook.subscribe(give);
  sessionInProgress.subscribe(give);
  document.addEventListener("visibilitychange", look);
  void database().then(
    (data) => data.changes.subscribe(give),
    () => {}, // said already
  );
}
