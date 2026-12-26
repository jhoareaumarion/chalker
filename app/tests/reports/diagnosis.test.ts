// @vitest-environment happy-dom
import { expect, it, vi } from "vitest";
import { peppy } from "../../src/bookings/automatically";
import type { CalendarReading } from "../../src/bookings/phone";
import { diagnosisOf } from "../../src/reports/diagnosis";
import { readFacts } from "../../src/reports/facts";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { bookings } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";

// What the diagnosis says of Peppy (#1341): its state and a code, never what its calendar holds.

const storage = vi.hoisted((): { data: Promise<unknown> } => ({ data: Promise.resolve() }));
vi.mock("../../src/storage/storage", () => ({ database: () => storage.data }));
vi.mock("../../src/account/phone", () => ({
  phone: { about: async () => ({ app: "0.1.23", android: "15", model: "Google Pixel 7" }) },
}));
const calendar = vi.hoisted(() => ({ reading: { state: "off" } as unknown }));
vi.mock("../../src/bookings/phone", () => ({
  peppyPhone: {
    state: async () => ({ connected: true }),
    read: async () => calendar.reading as CalendarReading,
    disconnect: async () => {},
  },
}));

const booked = {
  id: "4242",
  name: "Open Gym - Mezzanine",
  day: "2099-03-17",
  startsAt: "08:30:00",
  endsAt: "10:00:00",
};

const line = async () => {
  const said = diagnosisOf(await readFacts());
  return { said, peppy: said.split("\n").find((one) => one.startsWith("Peppy : ")) };
};

it("says the state of Peppy and the code of its last failure, and nothing of a booked class", async () => {
  const data = new Database(await openFile(nodeSqlite()));
  storage.data = Promise.resolve(data);
  expect((await line()).peppy).toBe("Peppy : inconnu");

  await peppy.open();
  expect((await line()).peppy).toBe("Peppy : connecté");

  calendar.reading = { state: "read", events: [booked] };
  await peppy.read();
  expect(await data.all(bookings)).toHaveLength(1);
  const read = await line();
  expect(read.peppy).toBe("Peppy : connecté");
  for (const one of ["Open Gym", "Mezzanine", booked.id, "2099", "08:30", "10:00", peppy.get().readAt ?? "?"]) {
    expect(read.said).not.toContain(one);
  }
  expect((await readFacts()).peppy).toEqual({ connected: true, reading: "read" });

  for (const state of ["refused", "missing"] as const) {
    calendar.reading = { state };
    await peppy.read();
    expect((await line()).peppy).toBe(`Peppy : connecté, dernière lecture : ${state}`);
  }

  await peppy.forget();
  expect((await line()).peppy).toBe("Peppy : non connecté");
});
