import { type Booking, readBookings } from "../rules/bookings";
import type { Day } from "../rules/days";
import { type Database, remove, save } from "../storage/database";
import { bookings, sessions } from "../storage/tables";
import type { CalendarReading, PeppyPhone } from "./phone";

/**
 * Reads the calendar of Peppy and brings the bookings up to it, with the planned sessions of the classes that moved
 * (ADR 0072), in one transaction. Whatever keeps it from being read changes nothing.
 */
export async function readCalendar(
  data: Database,
  phone: Pick<PeppyPhone, "read">,
  today: Day,
  now = new Date().toISOString(),
): Promise<CalendarReading["state"]> {
  const logbook = data.logbook.get();
  const reading = await phone.read();
  if (reading.state !== "read") return reading.state;
  await data.changeIn(logbook, async (read) => {
    const kept: readonly Booking[] = await read(bookings, "true");
    const plans = await read(sessions, "is_planned = 1 and performed_on >= ?", today);
    const { saved, removed, moved } = readBookings(kept, reading.events, plans, today, now);
    return [
      ...removed.map((id) => remove(bookings, id)),
      ...saved.map((booking) => save(bookings, booking)),
      ...moved.map((session) => save(sessions, session)),
    ];
  });
  return "read";
}
