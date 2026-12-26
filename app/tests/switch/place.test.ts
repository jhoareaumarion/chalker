import { expect, it } from "vitest";
import { type Database, remove, save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { IMPORTED } from "../../src/storage/open";
import { statement } from "../../src/storage/sqlite";
import {
  bodyWeights,
  brandReadings,
  nights,
  sessions,
  siteCopies,
  siteSwitches,
  wearableRecords,
  workouts,
} from "../../src/storage/tables";
import { keepPhones, keepSites, withSite } from "../../src/switch/place";
import { receivedChanges } from "../../src/switch/received";
import type { Loose } from "../site-copy/made-up-site";
import { brandReading, rows, weight } from "../storage/made-up";
import { compared, phoneWithCopy, sessionThere, site, uuid } from "./sides";

// The logbook that was chosen, once in place: nothing of either side is lost without having been said.

const later = () => new Date(Date.now() + 60_000).toISOString();

const note = (phone: Database, measuredOn = "2026-12-01") => {
  const at = new Date().toISOString();
  return phone.write(save(bodyWeights, { ...weight, id: newId(), measuredOn, createdAt: at, updatedAt: at }));
};

/** What the site received since: a night, a workout, a weigh-in. */
const received = (document: Loose) => {
  document.nights.push({
    ...document.nights[0],
    id: uuid(10),
    wakeDate: "2026-12-10",
    startsAt: "2026-12-09T22:00:00.000Z",
    endsAt: "2026-12-10T06:00:00.000Z",
  });
  document.workouts.push({
    ...document.workouts[0],
    id: uuid(11),
    sourceId: "new",
    startsAt: "2026-12-10T08:00:00.000Z",
    endsAt: "2026-12-10T09:00:00.000Z",
    sessionId: null,
    dismissedSessionId: null,
  });
  document.bodyWeights.push({ ...document.bodyWeights[1], id: uuid(12), sourceAt: "2026-12-10T07:00:00.000Z" });
};

it("the logbook of the site comes with what only this phone received", async () => {
  const both = await phoneWithCopy();
  const { phone, sqlite } = both;
  const night = {
    ...rows.nights[0],
    id: newId(),
    provider: "polar",
    wakeDate: "2026-12-11",
    startsAt: "2026-12-10T22:00:00.000Z",
    endsAt: "2026-12-11T06:00:00.000Z",
  };
  await phone.write(save(nights, night), save(brandReadings, brandReading));
  const { keeps, begun, seen, copy } = await compared(
    both,
    site((document) => sessionThere(document, uuid(1), later())),
  );
  expect(keeps).toBe("site");
  expect(await keepSites(phone, sqlite, begun, seen, both.base)).toBe(true);
  expect(await phone.find(sessions, uuid(1))).not.toBeNull();
  expect(await phone.find(nights, night.id)).toEqual(night);
  expect(await phone.all(brandReadings)).toEqual([brandReading]);
  expect(await phone.all(siteSwitches)).toEqual([
    { ...begun, kept: "site", copy: "the-copy", exportedAt: "2026-01-10T08:00:00.000Z" },
  ]);
  expect((await phone.all(siteCopies))[0]?.copiedAt).toBe(copy.copiedAt);
});

it("nothing is replaced when something was noted since the comparison", async () => {
  const both = await phoneWithCopy();
  const { begun, seen } = await compared(both);
  await note(both.phone);
  expect(await keepSites(both.phone, both.sqlite, begun, seen, both.base)).toBe(false);
  expect(await keepPhones(both.phone, both.sqlite, begun, seen)).toBe(false);
  expect(await both.phone.count("body_weights", "measured_on = '2026-12-01'")).toBe(1);
  expect(await both.phone.all(siteSwitches)).toEqual([]);
});

it("this logbook stays with what only the site received, and keeps the date of its copy", async () => {
  const both = await phoneWithCopy();
  const { phone, sqlite, base } = both;
  await note(phone);
  const { keeps, begun, seen } = await compared(both, site(received));
  expect(keeps).toBe("phone");
  expect(await keepPhones(phone, sqlite, begun, seen)).toEqual([]);
  expect(await phone.find(nights, uuid(10))).not.toBeNull();
  expect(await phone.find(workouts, uuid(11))).not.toBeNull();
  expect(await phone.find(bodyWeights, uuid(12))).not.toBeNull();
  expect(await phone.count("body_weights", "measured_on = '2026-12-01'")).toBe(1);
  expect(await phone.all(siteSwitches)).toEqual([begun]);
  expect((await phone.all(siteCopies))[0]?.copiedAt).toBe(base);
  // Asked again, nothing is there twice, and nobody is asked.
  const again = await compared(both, site(received));
  expect(again.keeps).toBe("phone");
  await withSite(sqlite, async (there) => expect(await receivedChanges(there, phone)).toEqual([]));
});

it("what was deleted here, or received here already, does not come", async () => {
  const both = await phoneWithCopy();
  const { phone, sqlite } = both;
  await note(phone);
  const document = site(received);
  const [night, workout, weighIn] = [document.nights[1], document.workouts[1], document.bodyWeights[3]];
  await phone.write(
    // The same ones, read by the app: other ids, and Polar corrected its day.
    save(nights, { ...night, id: "own-night", wakeDate: "2026-12-09" }),
    save(workouts, { ...workout, id: "own-workout", sourceId: "other-name" }),
    save(bodyWeights, {
      ...weight,
      id: "own-weight",
      source: "withings",
      sourceAt: weighIn.sourceAt,
      weightKg: null,
      fatMassKg: null,
      muscleMassKg: null,
    }),
    remove(workouts, "01900000-0000-7000-9000-00000000001d"),
  );
  const counts = () => Promise.all(["nights", "workouts", "body_weights"].map((table) => phone.count(table)));
  const before = await counts();
  const { begun, seen } = await compared(both, document);
  expect(await keepPhones(phone, sqlite, begun, seen)).toEqual([]);
  expect(await counts()).toEqual(before);
});

it("the raw data of a night comes with it, and a workout keeps its session only where it is", async () => {
  const both = await phoneWithCopy();
  const { phone, sqlite } = both;
  await note(phone);
  const [session] = await phone.all(sessions, "is_planned = 0");
  if (!session) throw new Error("There is none");
  await phone.write(
    save(sessions, { ...session, id: "only-here", parts: [], plannedSets: [], updatedAt: later() }),
    save(workouts, {
      ...rows.workouts[0],
      id: "of-here",
      sourceId: "of-here",
      startsAt: "2026-12-12T08:00:00.000Z",
      endsAt: "2026-12-12T09:00:00.000Z",
      sessionId: "only-here",
      dismissedSessionId: null,
    }),
    save(wearableRecords, { ...rows.wearableRecords[0], id: "raw", kind: "workout", sourceId: "of-here" }),
  );
  await compared(both);
  await withSite(sqlite, async (there) => {
    await there.write(...(await receivedChanges(phone, there)));
    expect(await there.find(workouts, "of-here")).toMatchObject({ sessionId: null });
    expect(await there.find(wearableRecords, "raw")).not.toBeNull();
  });
});

it("years of workouts all come, and are not read one by one", async () => {
  const both = await phoneWithCopy();
  const { phone, sqlite } = both;
  await compared(both);
  const [first] = rows.workouts;
  const ids = Array.from({ length: 250 }, (_, at) => `many-${String(at).padStart(3, "0")}`);
  await withSite(sqlite, async (there) => {
    const start = Date.parse("2020-01-01T08:00:00.000Z");
    const day = (at: number, hour = 0) => new Date(start + at * 86_400_000 + hour * 3_600_000).toISOString();
    await there.write(
      ...ids.map((id, at) =>
        save(workouts, {
          ...first,
          id,
          sourceId: id,
          startsAt: day(at),
          endsAt: day(at, 1),
          sessionId: null,
          dismissedSessionId: null,
        }),
      ),
    );
    there.find = () => Promise.reject(new Error("One by one"));
    await phone.write(...(await receivedChanges(there, phone)));
  });
  const come = (await phone.all(workouts, "id like 'many-%'")).map(({ id }) => id);
  expect(come.sort()).toEqual(ids);
});

it("the second check finds what this logbook has not, and the passage is not begun", async () => {
  const both = await phoneWithCopy();
  const { phone, sqlite } = both;
  await note(phone);
  const more = site((document) => sessionThere(document, uuid(1), later()));
  const { keeps, begun, seen } = await compared(both, more);
  expect(keeps).toBe("ask");
  // Said to the athlete, it is accounted for; forgotten, it is not.
  const missing = await keepPhones(phone, sqlite, { ...begun, leftOut: [] }, seen);
  expect(missing).toMatchObject([{ area: "sessions", site: "5", here: "4" }]);
  expect(await phone.all(siteSwitches)).toEqual([]);

  const again = await compared(both, more);
  expect(await keepPhones(phone, sqlite, again.begun, again.seen)).toEqual([]);
});

it("a set that was lost here is found, though the session has the same date", async () => {
  const both = await phoneWithCopy();
  const { phone, sqlite } = both;
  await note(phone);
  await phone.write([statement("delete from strength_sets where id = (select min(id) from strength_sets)")]);
  const { begun, seen } = await compared(both);
  expect(await keepPhones(phone, sqlite, begun, seen)).toMatchObject([{ area: "sessions" }]);
});

it("the end of the app while the logbook is put in place leaves the former one or the new one, whole", async () => {
  const both = await phoneWithCopy();
  const { phone, sqlite } = both;
  const { begun, seen } = await compared(
    both,
    site((document) => sessionThere(document, uuid(1), later())),
  );
  // The plugin says that the transaction failed: nothing of it stays.
  const broken = {
    ...sqlite,
    open: (name: string) =>
      name === IMPORTED
        ? sqlite.open(name).then((file) => ({
            ...file,
            query: async (...given: Parameters<typeof file.query>) => {
              if (given[0].includes("sqlite_schema")) throw new Error("Stopped");
              return file.query(...given);
            },
          }))
        : sqlite.open(name),
  };
  await expect(keepSites(phone, broken, begun, seen, both.base)).rejects.toThrow("Stopped");
  expect(await phone.count("sessions")).toBe(4);
  expect(await phone.all(siteSwitches)).toEqual([]);
});

it("what the site no longer has of the last copy does not come back with this phone's", async () => {
  const both = await phoneWithCopy();
  const { phone, sqlite, base } = both;
  const [night] = await phone.all(nights);
  if (!night) throw new Error("There is none");
  const { begun, seen } = await compared(
    both,
    site((document) => {
      document.nights = [];
      document.bodyWeights.splice(0, 1);
    }),
  );
  expect(await keepSites(phone, sqlite, begun, seen, base)).toBe(true);
  expect(await phone.all(nights)).toEqual([]);
  expect(await phone.count("body_weights")).toBe(2);
});
