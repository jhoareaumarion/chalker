import { afterEach, expect, it, vi } from "vitest";
import { type Change, remove, save } from "../../src/storage/database";
import { type SiteSwitch, sessions, siteSwitches } from "../../src/storage/tables";
import { deletionSeen, isSwitched, isUndone, readNotThere } from "../../src/switch/after";
import type { Site } from "../../src/switch/site";
import { undoneText } from "../../src/switch/words";
import { allSessions, siteSwitch } from "../storage/made-up";
import { phoneAlone, phoneWithCopy, uuid } from "./sides";

afterEach(() => vi.unstubAllEnvs());

const later = (base: string, ms: number) => new Date(Date.parse(base) + ms).toISOString();
const [made] = allSessions.values();
if (!made) throw new Error("No made-up session");
const noted = (n: number, performedOn: string, createdAt: string, updatedAt = createdAt): Change =>
  save(sessions, {
    ...made,
    id: uuid(n),
    performedOn,
    isPlanned: false,
    parts: [],
    plannedSets: [],
    createdAt,
    updatedAt,
  });

const passed = (more: Partial<SiteSwitch>) => save(siteSwitches, { ...siteSwitch, ...more });

it("lists what is not on the site since its copy: noted or corrected here, by day", async () => {
  const { phone, base } = await phoneWithCopy();
  await phone.write(passed({ kept: "phone", copiedAt: later(base, 60_000) }));
  // The logbook of the phone was kept: the site has it as its former copy was, not as the last one read it.
  await phone.write(
    noted(1, "2027-01-06", later(base, 10)),
    noted(2, "2027-01-03", later(base, 20)),
    noted(3, "2027-01-04", later(base, -10), later(base, 30)),
    noted(4, "2027-01-05", later(base, -10)),
    save(sessions, { ...made, id: uuid(5), isPlanned: true, parts: [], plannedSets: [], createdAt: later(base, 5) }),
  );
  const { sessions: found, since } = await readNotThere(phone);
  expect(found.map(({ id }) => id)).toEqual([uuid(2), uuid(3), uuid(1)]);
  expect(since).toBe(base);

  // The site was kept: all that was there at the copy of the switch is still there.
  await phone.write(passed({ kept: "site", copiedAt: later(base, 25) }));
  expect((await readNotThere(phone)).sessions.map(({ id }) => id)).toEqual([uuid(3)]);
});

it("lists all of a logbook that never came from the site", async () => {
  const { phone } = await phoneAlone();
  await phone.write(passed({ kept: "phone" }), noted(1, "2027-01-06", "2027-01-06T18:00:00.000Z"));
  expect(await readNotThere(phone)).toMatchObject({ since: null, sessions: [{ id: uuid(1) }] });
  await phone.write(remove(sessions, uuid(1)));
  expect((await readNotThere(phone)).sessions).toEqual([]);
});

it("counts them, with the day of the copy where the athlete is", () => {
  vi.stubEnv("TZ", "Europe/Paris");
  const copied = "2027-01-12T23:30:00.000Z";
  expect(undoneText(0, copied)).not.toContain("0");
  expect(undoneText(1, copied)).toContain("13 janv. 2027");
  expect(undoneText(2, copied)).toContain("2 séances");
  expect(undoneText(2, null)).toContain("2 séances");
  vi.stubEnv("TZ", "America/New_York");
  expect(undoneText(2, copied)).toContain("12 janv. 2027");
});

it("tells the switch that the site has undone from a former one", () => {
  const row = { ...siteSwitch, switchedAt: "2027-01-12T17:22:00.000Z" };
  const open: Site = {
    state: "open",
    switchedAt: null,
    switchedWith: null,
    deletionFrom: "2027-02-11",
    deletedAt: null,
    undone: { at: "2027-01-15T09:00:00.000Z", switchedAt: row.switchedAt },
    connectedApps: [],
  };
  expect(isUndone(row, open)).toBe(true);
  expect(isSwitched(row, open)).toBe(false);
  const again = { ...row, switchedAt: "2027-01-20T17:22:00.000Z" };
  expect(isUndone(again, open)).toBe(false);
  expect(isSwitched(again, open)).toBe(true);
  expect(isSwitched(row, null)).toBe(true); // not heard yet
  expect(isSwitched({ ...row, switchedAt: null }, open)).toBe(false);
  expect(isUndone(null, open)).toBe(false);
});

it("says once that the logbook was deleted", () => {
  const kept = new Map<string, string>();
  vi.stubGlobal("localStorage", {
    getItem: (key: string) => kept.get(key) ?? null,
    setItem: (key: string, value: string) => kept.set(key, value),
    removeItem: (key: string) => kept.delete(key),
  });
  const at = "2027-02-12T03:00:00.000Z";
  expect(deletionSeen.is(at)).toBe(false);
  deletionSeen.see(at);
  expect(deletionSeen.is(at)).toBe(true);
  expect(deletionSeen.is("2027-03-12T03:00:00.000Z")).toBe(false);
  deletionSeen.forget();
  expect(deletionSeen.is(at)).toBe(false);
  vi.unstubAllGlobals();
});
