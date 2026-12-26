import type { Day } from "../rules/days";
import { SESSION_REMINDER_DELAY_MS, SESSION_REMINDER_EXPIRY_MS, type SessionReminder } from "../rules/session-rules";
import { texts } from "./texts";

// The reminders there should be, from the plans (ADR 0031): the one place that works them out. The phone then matches
// them (ReminderCenter.java), so no screen says anything about reminders.

export interface Plan {
  readonly id: string;
  readonly performedOn: Day;
  readonly performedAt: string;
  /** For a class booked in Peppy, which reminds of it already (ADR 0072): there is none before it. */
  readonly booked?: boolean;
}

export interface Reminder {
  /** Its own for a plan at a day and a time: one moved is reminded again, as on the site. */
  readonly key: string;
  readonly session: string;
  readonly kind: SessionReminder | "brand";
  /** The day and the time on the clock: the phone works out the instant in the zone it is in. */
  readonly date: Day;
  readonly time: string;
  /** Due from `from` to `until`, in milliseconds after that instant. */
  readonly from: number;
  readonly until: number;
  readonly title: string;
  /** What a tap opens. */
  readonly address: string;
  /** Shown even when the athlete has not turned on the reminders of the sessions; Android still has to allow it. */
  readonly always?: true;
}

/** Said before a brand no longer gives what is oldest (src/readings/): its title and its text name no figure. */
export interface BrandWarning {
  readonly brand: string;
  readonly on: Day;
  readonly title: string;
  readonly text: string;
  readonly address: string;
}

export interface ReminderList {
  readonly channel: string;
  readonly reminders: readonly Reminder[];
  /** One of them is drawn when a reminder is shown, so that it does not always read the same. */
  readonly bodies: Readonly<Record<SessionReminder | "brand", readonly string[]>>;
  /** The session being done, which is not reminded of itself. */
  readonly held: string | null;
}

/** How many lines each reminder has (`SessionReminders.Lines`). */
const LINES = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12] as const;

/** When a warning of a brand is shown: once, and no longer after a week. */
const WARNED_AT = "10:00:00";
const WARNED_FOR = 7 * 24 * 60 * 60 * 1000;

export function reminderList(
  plans: readonly Plan[],
  held: string | null,
  warnings: readonly BrandWarning[] = [],
): ReminderList {
  const reminders = plans.flatMap(({ id, performedOn: date, performedAt: time, booked }): Reminder[] => {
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
      ...(booked
        ? []
        : [
            of(
              "before",
              -SESSION_REMINDER_DELAY_MS,
              0,
              texts("Reminder.Before.Title", time.slice(0, 5)),
              `/sessions/${id}`,
            ),
          ]),
      // The page where saving validates the plan (#204).
      of("after", after, after + SESSION_REMINDER_EXPIRY_MS, texts("Reminder.After.Title"), `/sessions/${id}/edit`),
    ];
  });
  const warned = warnings.map(
    ({ brand, on, title, address }): Reminder => ({
      key: `${brand}|${on}`, // another one after the next reading, which takes this one away
      session: "",
      kind: "brand",
      date: on,
      time: WARNED_AT,
      from: 0,
      until: WARNED_FOR,
      title,
      address,
      always: true,
    }),
  );
  return {
    channel: texts("Channel"),
    reminders: [...reminders, ...warned],
    bodies: {
      before: LINES.map((line) => texts(`Reminder.Before.Body.${line}`)),
      after: LINES.map((line) => texts(`Reminder.After.Body.${line}`)),
      brand: warnings.slice(0, 1).map(({ text }) => text), // one brand alone does not keep what it measured
    },
    held,
  };
}
