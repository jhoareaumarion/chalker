import { catalogues } from "../../catalogues";
import { allMovements, allRecords, shared, theAthlete } from "../../data/shared";
import { type Booking, openBookings } from "../../rules/bookings";
import type { Day } from "../../rules/days";
import type { CalendarSession } from "../../rules/session-calendar";
import { SESSION_LIST_PAGE_SIZE, type SessionRow, sessionListOpened, sessionRowsOf } from "../../rules/session-rows";
import { compareText } from "../../rules/strings";
import type { Database } from "../../storage/database";
import { bookings, type Kind, sessions, workouts } from "../../storage/tables";
import { readProposals } from "./watchData";

// What the list of the sessions reads: a few columns of all of them for the calendar, and whole the ones that it shows.

const having = (...types: readonly string[]) =>
  `exists (select 1 from session_parts where session_id = sessions.id and type in (${types.map((t) => `'${t}'`).join(", ")}))`;

/** A session, or a booked class that has none (ADR 0072), in the calendar and in the list. */
export interface Mark extends CalendarSession {
  readonly performedAt: string;
  readonly booking?: Booking;
}

/** The marks of the calendar, in the order of the list. */
const marks: Pick<Kind<Mark>, "read"> = {
  async read(query, where, values) {
    const rows = await query(
      `select id, performed_on, performed_at, is_planned, ${having("amrap", "for_time", "emom")} as wod,
        ${having("strength")} as strength, ${having("accessory")} as renfo
        from sessions where ${where} order by performed_on desc, performed_at desc, created_at desc, id desc`,
      values,
    );
    return rows.map((row) => ({
      id: String(row.id),
      performedOn: String(row.performed_on),
      performedAt: String(row.performed_at),
      planned: row.is_planned === 1,
      wod: row.wod === 1,
      strength: row.strength === 1,
      renfo: row.renfo === 1,
    }));
  },
};

export const allMarks = shared((data) => data.all(marks));

/** The classes of the coming days take their place among them, as plans without a type. */
async function withBookings(data: Database, today: Day): Promise<readonly Mark[]> {
  const all = await allMarks(data);
  const coming = all.filter(({ performedOn }) => performedOn >= today);
  const open = openBookings(await data.all(bookings), coming, today);
  if (open.length === 0) return all;
  const classes = open.map((booking) => ({
    id: `booking:${booking.id}`,
    performedOn: booking.day,
    performedAt: booking.startsAt,
    planned: true,
    wod: false,
    strength: false,
    renfo: false,
    booking,
  }));
  // The former days keep their order, and there may be years of them.
  const latestFirst = (a: Mark, b: Mark) =>
    compareText(b.performedOn, a.performedOn) || compareText(b.performedAt, a.performedAt);
  return [...[...coming, ...classes].toSorted(latestFirst), ...all.slice(coming.length)];
}

/** The cards already worked out: the next ones are added to them, until the data changes. */
const theRows = shared(async (_: Database): Promise<Map<string, SessionRow>> => new Map());

export const idsIn = "in (select value from json_each(?))";

/** Rows of whole sessions, with all that their cards say. */
export async function rowsOf(data: Database, where: string, given: string): Promise<readonly SessionRow[]> {
  const those = await data.all(sessions, where, given);
  const linked = await data.all(workouts, `session_id ${idsIn}`, JSON.stringify(those.map(({ id }) => id)));
  return sessionRowsOf(those, {
    movements: await allMovements(data),
    records: await allRecords(data),
    catalogue: catalogues.movements,
    benchmarks: catalogues.benchmarks,
    sex: (await theAthlete(data)).sex,
    workouts: linked,
  });
}

/**
 * The list draws the sessions from the place `from` to the place `to`, and leaves out those before and after: a day of
 * years ago is shown without all that came since. From the first one, it goes at least as far as when it opens.
 */
export async function readSessions(data: Database, today: Day, from: number, to: number) {
  const all = await withBookings(data, today);
  const start = startOfDay(all, Math.min(from, all.length - SESSION_LIST_PAGE_SIZE));
  const opened = sessionListOpened(
    all.map(({ performedOn }) => performedOn),
    today,
  );
  const shown = all.slice(start, start === 0 ? Math.max(opened, to) : to);
  const rows = await theRows(data);
  const missing = shown.filter(({ id, booking }) => !booking && !rows.has(id)).map(({ id }) => id);
  if (missing.length > 0) {
    for (const row of await rowsOf(data, `id ${idsIn}`, JSON.stringify(missing))) rows.set(row.session.id, row);
  }
  const drawn = shown.flatMap(({ id }) => rows.get(id) ?? []);
  const cards = shown.flatMap(({ id, booking }): ListCard[] => {
    const row = rows.get(id);
    return booking ? [{ id, day: booking.day, booking }] : row ? [{ id, day: row.session.performedOn, row }] : [];
  });
  return {
    today,
    all,
    from: start,
    cards,
    proposals: await readProposals(data, drawn, today),
    movements: await allMovements(data),
  };
}

/** A card of the list: a session, or a booked class. */
export type ListCard = { readonly id: string; readonly day: Day } & (
  | { readonly row: SessionRow; readonly booking?: undefined }
  | { readonly booking: Booking; readonly row?: undefined }
);

/** The first session of the day of that one: a day is never drawn without its heading. */
function startOfDay(all: readonly CalendarSession[], at: number): number {
  let start = Math.max(at, 0);
  while (start > 0 && all[start - 1]?.performedOn === all[start]?.performedOn) start--;
  return start;
}

export type SessionsRead = Awaited<ReturnType<typeof readSessions>>;
