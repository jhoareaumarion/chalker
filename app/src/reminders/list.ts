import type { Day } from "../rules/days";
import { SESSION_REMINDER_DELAY_MS, SESSION_REMINDER_EXPIRY_MS, type SessionReminder } from "../rules/session-rules";
import { texts } from "./texts";

// The reminders there should be, from the plans (ADR 0031): the one place that works them out. The phone then matches
// them (ReminderCenter.java), so no screen says anything about reminders.

export interface Plan {
  readonly id: string;
  readonly performedOn: Day;
  readonly performedAt: string;
}

export interface Reminder {
  /** Its own for a plan at a day and a time: one moved is reminded again, as on the site. */
  readonly key: string;
  readonly session: string;
  readonly kind: SessionReminder;
  /** The day and the time on the clock: the phone works out the instant in the zone it is in. */
  readonly date: Day;
  readonly time: string;
  /** Due from `from` to `until`, in milliseconds after that instant. */
  readonly from: number;
  readonly until: number;
  readonly title: string;
  /** What a tap opens. */
  readonly address: string;
}

export interface ReminderList {
  readonly channel: string;
  readonly reminders: readonly Reminder[];
  /** One of them is drawn when a reminder is shown, so that it does not always read the same. */
  readonly bodies: Readonly<Record<SessionReminder, readonly string[]>>;
  /** The session being done, which is not reminded of itself. */
  readonly held: string | null;
}

/** How many lines each reminder has (`SessionReminders.Lines`). */
const LINES = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12] as const;

export function reminderList(plans: readonly Plan[], held: string | null): ReminderList {
  const reminders = plans.flatMap(({ id, performedOn: date, performedAt: time }): Reminder[] => {
    const of = (kind: SessionReminder, from: number, until: number, title: string, address: string) => ({
      key: `${id}|${date}|${time}|${kind}`,
      session: id,
      kind,
      date,
      time,
      from,
      until,
      title,
      address,
    });
    const after = SESSION_REMINDER_DELAY_MS;
    return [
      of("before", -SESSION_REMINDER_DELAY_MS, 0, texts("Reminder.Before.Title", time.slice(0, 5)), `/sessions/${id}`),
      // The page where saving validates the plan (#204).
      of("after", after, after + SESSION_REMINDER_EXPIRY_MS, texts("Reminder.After.Title"), `/sessions/${id}/edit`),
    ];
  });
  return {
    channel: texts("Channel"),
    reminders,
    bodies: {
      before: LINES.map((line) => texts(`Reminder.Before.Body.${line}`)),
      after: LINES.map((line) => texts(`Reminder.After.Body.${line}`)),
    },
    held,
  };
}
