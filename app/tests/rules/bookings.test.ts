import { describe, expect, it } from "vitest";
import { type BookedEvent, type Booking, bookingAt, readBookings } from "../../src/rules/bookings";
import type { Session } from "../../src/rules/session";
import { allSessions } from "../storage/made-up";

// The classes booked in Peppy (ADR 0072): a rule of the app alone, without a case of the C#.

const TODAY = "2026-12-26";
const NOW = "2026-12-26T17:42:00.000Z";

const openGym: BookedEvent = {
  id: "1",
  name: "Open Gym - Mezzanine",
  day: "2026-12-31",
  startsAt: "08:30:00",
  endsAt: "10:00:00",
};
const kept: Booking = { ...openGym, notGoing: false };
const NOTHING = { saved: [], removed: [], moved: [] };

const [some] = [...allSessions.values()];
if (!some) throw new Error("No session");
const plan = (performedAt: string, change: Partial<Session> = {}): Session => ({
  ...some,
  isPlanned: true,
  performedOn: openGym.day,
  performedAt,
  remindedBeforeAt: NOW,
  remindedAfterAt: NOW,
  ...change,
});

const read = (before: readonly Booking[], seen: readonly BookedEvent[], sessions: readonly Session[] = []) =>
  readBookings(before, seen, sessions, TODAY, NOW);

describe("a reading of the calendar", () => {
  it("adds a class that was booked", () => {
    expect(read([], [openGym])).toEqual({ ...NOTHING, saved: [kept] });
  });

  it("changes nothing when it is read twice, a class that the athlete is not going to included", () => {
    expect(read([kept], [openGym], [plan("08:30:00")])).toEqual(NOTHING);
    expect(read([{ ...kept, notGoing: true }], [openGym])).toEqual(NOTHING);
  });

  it("shows again a class that was cancelled, then booked again: Peppy adds a second event", () => {
    const again = { ...openGym, id: "108" };
    expect(read([{ ...kept, notGoing: true }], [openGym, again])).toEqual({
      ...NOTHING,
      saved: [{ ...again, notGoing: false }],
    });
  });

  it("takes away a class that is no longer in the calendar, and leaves its session", () => {
    expect(read([kept], [], [plan("08:30:00")])).toEqual({ ...NOTHING, removed: ["1"] });
  });

  it("takes away a class whose day is over, and keeps one of this morning", () => {
    const yesterday = { ...openGym, day: "2026-12-25" };
    const morning = { ...openGym, id: "2", day: TODAY };
    expect(
      read(
        [
          { ...yesterday, notGoing: false },
          { ...morning, notGoing: false },
        ],
        [yesterday, morning],
      ),
    ).toEqual({ ...NOTHING, removed: ["1"] });
    expect(read([], [yesterday])).toEqual(NOTHING);
  });

  it("takes another name under a known number for another class", () => {
    const other = { ...openGym, name: "WOD", startsAt: "09:00:00" };
    expect(read([{ ...kept, notGoing: true }], [other], [plan("08:30:00")])).toEqual({
      ...NOTHING,
      saved: [{ ...other, notGoing: false }],
    });
  });
});

describe("a class that moved", () => {
  const later = { ...openGym, day: "2027-01-02", startsAt: "10:00:00", endsAt: "11:30:00" };
  const after = (sessions: readonly Session[], before: readonly Booking[] = [kept]) =>
    read(before, [later], sessions).moved.map(({ performedOn, performedAt }) => `${performedOn} ${performedAt}`);

  it("takes its planned session along, to be reminded again", () => {
    const session = plan("08:30:00");
    expect(read([kept], [later], [session])).toEqual({
      saved: [{ ...later, notGoing: false }],
      removed: [],
      moved: [
        {
          ...session,
          performedOn: "2027-01-02",
          performedAt: "10:00:00",
          remindedBeforeAt: null,
          remindedAfterAt: null,
          updatedAt: NOW,
        },
      ],
    });
  });

  it("keeps the session as far from its start as it was", () => {
    expect(after([plan("08:15:00"), plan("09:00:00")])).toEqual(["2027-01-02 09:45:00", "2027-01-02 10:30:00"]);
  });

  it("leaves a session done, one at another time, one without a time, and that of another day", () => {
    const others = [
      plan("08:30:00", { isPlanned: false }),
      plan("18:30:00"),
      plan("00:00:00"),
      plan("08:30:00", { performedOn: "2026-12-30" }),
    ];
    expect(after(others)).toEqual([]);
  });

  it("leaves the session of a class that the athlete is not going to, which stays marked", () => {
    const { saved, moved } = read([{ ...kept, notGoing: true }], [later], [plan("08:30:00")]);
    expect(saved).toEqual([{ ...later, notGoing: true }]);
    expect(moved).toEqual([]);
  });

  it("moves the session once when the next class moves too", () => {
    const next = { ...openGym, id: "2", name: "WOD", startsAt: "10:00:00", endsAt: "11:00:00" };
    const { moved } = read(
      [kept, { ...next, notGoing: false }],
      [
        { ...openGym, startsAt: "10:00:00", endsAt: "11:30:00" },
        { ...next, startsAt: "12:00:00", endsAt: "13:00:00" },
      ],
      [plan("08:30:00")],
    );
    expect(moved.map(({ performedAt }) => performedAt)).toEqual(["10:00:00"]);
  });

  it("follows the one that moved of two events of the same class", () => {
    const { moved } = read([kept, { ...kept, id: "108" }], [openGym, { ...later, id: "108" }], [plan("08:30:00")]);
    expect(moved.map(({ performedOn }) => performedOn)).toEqual(["2027-01-02"]);
  });

  it("never gives a session the time 00:00, which is none", () => {
    const { moved } = read([kept], [{ ...openGym, startsAt: "00:10:00", endsAt: "01:00:00" }], [plan("08:05:00")]);
    expect(moved.map(({ performedAt }) => performedAt)).toEqual(["00:01:00"]);
  });
});

describe("the class of a session", () => {
  const next = { ...openGym, id: "2", startsAt: "10:00:00", endsAt: "11:00:00" };
  const at = (time: string) => bookingAt([next, openGym], openGym.day, time)?.id ?? null;

  it("counts from 30 minutes before the start until the end", () => {
    expect([at("07:59:59"), at("08:00:00"), at("09:00:00"), at("10:59:59"), at("11:00:00")]).toEqual([
      null,
      "1",
      "1",
      "2",
      null,
    ]);
  });

  it("is the one that has begun, between two that follow each other", () => {
    expect([at("09:45:00"), at("10:00:00")]).toEqual(["1", "2"]);
  });

  it("is none on another day, or without a time", () => {
    expect(bookingAt([openGym], "2026-12-30", "08:30:00")).toBeNull();
    expect(bookingAt([{ ...openGym, startsAt: "00:00:00" }], openGym.day, "00:00:00")).toBeNull();
  });
});
