import type { Day } from "./days";
import type { Session } from "./session";
import { compareText } from "./strings";

// The classes booked in Peppy (ADR 0072). A rule of the app alone: the site has none of it.

/** A class, whatever the events it has. */
export interface BookedClass {
  /** « Open Gym - Mezzanine ». */
  readonly name: string;
  readonly day: Day;
  /** "08:30:00". */
  readonly startsAt: string;
  /** Never before the start. */
  readonly endsAt: string;
}

/** An event of Peppy in the calendar of the phone, at the time of the box. */
export interface BookedEvent extends BookedClass {
  /** Its number on this phone. The same class booked again has another one. */
  readonly id: string;
}

export interface Booking extends BookedEvent {
  /** « Je n'y vais plus »: Peppy leaves a cancelled class in the calendar. */
  readonly notGoing: boolean;
}

/** The athlete chooses what they do: Chalker offers a session. */
export const isOpenGym = ({ name }: Pick<BookedClass, "name">) => name.toLowerCase().includes("open gym");

/** Every class is at CrossFit MVP (owner, 2026-12-26), and only its name says when it is upstairs. */
export const areaOfClass = ({ name }: Pick<BookedClass, "name">) =>
  name.toLowerCase().includes("mezzanine") ? "mvp-mezzanine" : "mvp-floor";

type Times = Pick<BookedEvent, "day" | "startsAt" | "endsAt">;

/** A session belongs to a class from this long before it: a plan that is run takes the time at which it was begun. */
const EARLY_SECONDS = 30 * 60;

const LAST_SECOND = 86_399;

const secondsOf = (time: string) => {
  const [hours = 0, minutes = 0, seconds = 0] = time.split(":").map(Number);
  return hours * 3600 + minutes * 60 + seconds;
};

const timeOf = (seconds: number) =>
  [Math.floor(seconds / 3600), Math.floor(seconds / 60) % 60, seconds % 60]
    .map((part) => String(part).padStart(2, "0"))
    .join(":");

const sameTimes = (a: Times, b: Times) => a.day === b.day && a.startsAt === b.startsAt && a.endsAt === b.endsAt;

/** Two events of one class: it was cancelled, then booked again. */
export const sameClass = (a: BookedClass, b: BookedClass) => a.name === b.name && sameTimes(a, b);

/**
 * The one of these classes that a session at this day and time belongs to: the last that has begun, or else the first to
 * come. Null without one, and for a session without a time (00:00).
 */
export function bookingAt<T extends Times>(classes: readonly T[], day: Day, time: string): T | null {
  const at = secondsOf(time);
  if (at === 0) return null;
  const around = classes
    .filter((one) => one.day === day && at >= secondsOf(one.startsAt) - EARLY_SECONDS && at < secondsOf(one.endsAt))
    .toSorted((a, b) => secondsOf(a.startsAt) - secondsOf(b.startsAt));
  return around.findLast((one) => secondsOf(one.startsAt) <= at) ?? around[0] ?? null;
}

/** The classes to come, in time order: neither one that the athlete is not going to, nor two events of the same one. */
export function distinctClasses(bookings: readonly Booking[], today: Day): readonly Booking[] {
  const going = bookings
    .filter(({ notGoing, day }) => !notGoing && day >= today)
    .toSorted((a, b) => compareText(a.day, b.day) || secondsOf(a.startsAt) - secondsOf(b.startsAt));
  return going.filter((one, at) => going.findIndex((other) => sameClass(other, one)) === at);
}

/** A class to come, and the session that was prepared for it. */
export interface PreparedClass {
  readonly booking: Booking;
  readonly session: Session | null;
}

/**
 * The class that Accueil shows, with its plan when it has one: the next that is not done yet. `shown` is the session
 * that Accueil already shows, which says its own class.
 */
export function nextClass(
  bookings: readonly Booking[],
  sessions: readonly Session[],
  shown: Session | null,
  today: Day,
): PreparedClass | null {
  const classes = distinctClasses(bookings, today);
  for (const booking of classes) {
    const own = sessions.filter((one) => bookingAt(classes, one.performedOn, one.performedAt) === booking);
    if (own.some((one) => !one.isPlanned || one.id === shown?.id)) continue;
    return { booking, session: own[0] ?? null };
  }
  return null;
}

/** The class that a plan is for; null for a session that is done: nothing of the calendar changes it. */
export const classOf = (
  bookings: readonly Booking[],
  session: Pick<Session, "isPlanned" | "performedOn" | "performedAt">,
  today: Day,
): Booking | null =>
  session.isPlanned ? bookingAt(distinctClasses(bookings, today), session.performedOn, session.performedAt) : null;

/** Those that have no session, planned or done. `sessions` holds at least those from today on. */
export function openBookings(
  bookings: readonly Booking[],
  sessions: readonly Pick<Session, "performedOn" | "performedAt">[],
  today: Day,
): readonly Booking[] {
  const classes = distinctClasses(bookings, today);
  const taken = new Set(sessions.map((session) => bookingAt(classes, session.performedOn, session.performedAt)));
  return classes.filter((one) => !taken.has(one));
}

export interface BookingChanges {
  /** New, or changed. */
  readonly saved: readonly Booking[];
  /** The ids of those that go. */
  readonly removed: readonly string[];
  /** The planned sessions that follow their class. */
  readonly moved: readonly Session[];
}

/**
 * What a reading of the calendar changes (ADR 0072, section 3). `seen` is every event of Peppy from today on; a calendar
 * that could not be read is not given here, and changes nothing.
 */
export function readBookings(
  kept: readonly Booking[],
  seen: readonly BookedEvent[],
  sessions: readonly Session[],
  today: Day,
  now: string,
): BookingChanges {
  const former = new Map(kept.map((booking) => [booking.id, booking]));
  const coming = seen.filter(({ day }) => day >= today);
  const saved: Booking[] = [];
  /** Where each class that moved went, by its id. */
  const movedTo = new Map<string, Times>();
  for (const { id, name, day, startsAt, endsAt } of coming) {
    const before = former.get(id);
    // Another name under a known number is another class.
    const same = before?.name === name ? before : null;
    const booking = { id, name, day, startsAt, endsAt, notGoing: same?.notGoing ?? false };
    if (same && sameTimes(same, booking)) continue;
    saved.push(booking);
    if (same) movedTo.set(id, booking);
  }
  const ids = new Set(coming.map(({ id }) => id));
  return {
    saved,
    removed: kept.filter(({ id }) => !ids.has(id)).map(({ id }) => id),
    moved: movedTo.size === 0 ? [] : sessions.flatMap((session) => following(session, kept, movedTo, now) ?? []),
  };
}

/** A planned session at the new time of its class, as far from the start as it was; null when it stays. */
function following(
  session: Session,
  kept: readonly Booking[],
  movedTo: ReadonlyMap<string, Times>,
  now: string,
): Session | null {
  if (!session.isPlanned) return null;
  const going = kept.filter(({ notGoing }) => !notGoing);
  const from = bookingAt(going, session.performedOn, session.performedAt);
  if (!from) return null;
  // The same class may be there twice, cancelled then booked again: the one that moved is the one that is booked.
  const to = going.filter((one) => sameClass(one, from)).map(({ id }) => movedTo.get(id));
  const target = to.find((times) => times !== undefined);
  if (!target) return null;
  const at = secondsOf(target.startsAt) + secondsOf(session.performedAt) - secondsOf(from.startsAt);
  return {
    ...session,
    performedOn: target.day,
    // Never 00:00, which is no time.
    performedAt: timeOf(Math.min(Math.max(at, 60), LAST_SECOND)),
    // As a plan that the athlete moves: reminded again.
    remindedBeforeAt: null,
    remindedAfterAt: null,
    updatedAt: now,
  };
}
