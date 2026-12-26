import { forgotten, runDraft } from "../data/sessionDrafts";
import { type Booking, sameClass } from "../rules/bookings";
import { type Database, remove, save } from "../storage/database";
import { bookings, sessions } from "../storage/tables";

/**
 * « Je n'y vais plus »: every event of the class is marked, and stays so for as long as the calendar has it (ADR 0072).
 * The same class booked again is another event, and shows again. Gives the numbers marked, to take it back. `session`: the plan of the class that the
 * athlete chose to delete with it.
 */
export async function notGoing(
  data: Database,
  booking: Booking,
  session: string | null = null,
): Promise<readonly string[]> {
  let marked: readonly string[] = [];
  await data.changeIn(data.logbook.get(), async (all) => {
    const same = (await all(bookings, "not_going = 0")).filter((one) => sameClass(one, booking));
    marked = same.map(({ id }) => id);
    return [
      ...same.map((one) => save(bookings, { ...one, notGoing: true })),
      ...(session === null ? [] : [remove(sessions, session), forgotten(session), forgotten(runDraft(session))]),
    ];
  });
  return marked;
}

/** Those that left the calendar meanwhile do not come back. */
export const goingAgain = (data: Database, ids: readonly string[]) =>
  data.changeIn(data.logbook.get(), async (all) =>
    (await all(bookings, "not_going = 1"))
      .filter(({ id }) => ids.includes(id))
      .map((one) => save(bookings, { ...one, notGoing: false })),
  );
