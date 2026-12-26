import { expect, it } from "vitest";
import type { CalendarReading } from "../../src/bookings/phone";
import { readCalendar } from "../../src/bookings/reading";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { bookings, sessions } from "../../src/storage/tables";
import { allSessions, fill } from "../storage/made-up";
import { newSqlite } from "../storage/node";

const TODAY = "2026-12-26";
const event = {
  id: "7",
  name: "Open Gym - Mezzanine",
  day: "2026-12-31",
  startsAt: "08:30:00",
  endsAt: "10:00:00",
};

const phone = (reading: CalendarReading) => ({ read: async () => reading });
const seen = (...events: (typeof event)[]) => phone({ state: "read", events });

async function filled() {
  const data = new Database(await openFile(await newSqlite()));
  await fill(data);
  return data;
}

it("keeps what the calendar has, and moves the session of a class that moved with it", async () => {
  const data = await filled();
  const [session] = [...allSessions.values()];
  if (!session) throw new Error("No session");
  const plan = { ...session, isPlanned: true, rpe: null, performedOn: event.day, performedAt: "08:30:00" };
  await data.write(save(sessions, { ...plan, durationSeconds: null, durationSource: null }));

  expect(await readCalendar(data, seen(event), TODAY)).toBe("read");
  expect(await data.all(bookings)).toEqual([{ ...event, notGoing: false }]);

  await readCalendar(data, seen({ ...event, startsAt: "09:00:00" }), TODAY);
  expect((await data.all(bookings)).map(({ startsAt }) => startsAt)).toEqual(["09:00:00"]);
  const moved = await data.find(sessions, session.id);
  expect(moved?.performedAt).toBe("09:00:00");
  expect(moved?.parts).toEqual(session.parts);
});

it("changes nothing when the calendar cannot be read, nor when it says the same", async () => {
  const data = await filled();
  await readCalendar(data, seen(event), TODAY);
  const changes = data.changes.get();

  for (const state of ["off", "refused", "missing"] as const) {
    expect(await readCalendar(data, phone({ state }), TODAY)).toBe(state);
  }
  await expect(readCalendar(data, { read: () => Promise.reject(new Error("No answer")) }, TODAY)).rejects.toThrow();
  await readCalendar(data, seen(event), TODAY);

  expect(await data.all(bookings)).toEqual([{ ...event, notGoing: false }]);
  expect(data.changes.get()).toBe(changes);
});
