/**
 * The classes booked in Peppy, as the calendar of this phone has them (#1301, ADR 0072): a row an event, whose id is the
 * number of the event on this phone. They are no entry of the athlete's: neither `changed_at` nor a mark in `deletions`.
 */
export const bookings: readonly string[] = [
  `create table bookings (
  id text not null primary key,
  name text not null,
  day text not null check (day is date(day)),
  starts_at text not null check (starts_at is time(starts_at)),
  ends_at text not null check (ends_at is time(ends_at)),
  not_going integer not null check (not_going in (0, 1)),
  constraint ck_bookings_times check (ends_at >= starts_at)
) strict`,
];
