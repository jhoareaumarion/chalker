import type { Day } from "../rules/days";
import { type Database, remove } from "../storage/database";
import { bookings } from "../storage/tables";
import { store } from "../store";
import type { CalendarReading, PeppyPhone } from "./phone";
import { readCalendar } from "./reading";

export interface PeppyState {
  /** Null until the phone has said. */
  readonly connected: boolean | null;
  /** How the last reading since the app opened ended; null before the first one. */
  readonly reading: Exclude<CalendarReading["state"], "off"> | null;
  /** When the calendar was last read since the app opened. */
  readonly readAt: string | null;
}

/** "blocked": refused, and Android asks no more: only its settings give the permission. */
export type PeppyEnd = "connected" | "refused" | "blocked" | "failed";

export interface Outside {
  readonly database: () => Promise<Database>;
  readonly phone: PeppyPhone;
  readonly today: () => Day;
}

const OFF: PeppyState = { connected: false, reading: null, readAt: null };

/** The connection to Peppy (ADR 0072): whether it is there, and when its calendar is read. */
export function peppyConnection({ database, phone, today }: Outside) {
  const state = store<PeppyState>({ ...OFF, connected: null });
  /** One thing at a time: a disconnection comes after the reading under way, which would write its rows again. */
  let last: Promise<unknown> = Promise.resolve();
  const inTurn = <T>(work: () => Promise<T>): Promise<T> => {
    const mine = last.then(work);
    last = mine.catch(() => {});
    return mine;
  };

  const read = async () => {
    if (!state.get().connected) return;
    const reading = await readCalendar(await database(), phone, today());
    if (reading === "off") return state.set(OFF);
    const readAt = reading === "read" ? new Date().toISOString() : state.get().readAt;
    state.set({ connected: true, reading, readAt });
  };

  const forget = async () => {
    await phone.disconnect();
    state.set(OFF);
  };

  return {
    get: state.get,
    subscribe: state.subscribe,

    /** Once, when the app opens. Never fails. */
    open: () =>
      inTurn(async () => {
        const { connected } = await phone.state().catch(() => OFF);
        state.set({ ...OFF, connected: connected === true });
      }),

    /** A calendar that gives no answer leaves everything as it was, until the next reading. */
    read: () => inTurn(read).catch(() => {}),

    /** Asks for the permission, then reads. Never fails. */
    connect: (): Promise<PeppyEnd> =>
      inTurn(async () => {
        const end = await phone.connect().catch(() => null);
        if (!end) return "failed";
        if (!end.connected) return end.asks ? "refused" : "blocked";
        state.set({ ...OFF, connected: true });
        await read().catch(() => {});
        return "connected";
      }),

    /** The bookings go, the sessions stay. Fails when the phone could not forget it: Peppy is still connected. */
    disconnect: () =>
      inTurn(async () => {
        await forget();
        const data = await database();
        await data.changeIn(data.logbook.get(), async (all) =>
          (await all(bookings, "true")).map(({ id }) => remove(bookings, id)),
        );
      }),

    /** The same for the erasing of everything, which empties the tables itself. */
    forget: () => inTurn(forget),
  };
}
