import { expect, it } from "vitest";
import { polarWorkoutsDraw, polarWorkoutsStart } from "../../src/rules/polar-workouts";
import { compare } from "../comparison/compare";

compare("polar-exercises", ({ data }: { data: string }) =>
  polarWorkoutsDraw(data, "Xk3aP0", "2026-12-15T17:05:00.000Z", () => "new"),
);

// The start is private in WatchArchive.cs: what its tests expect.

const start = (start_time: unknown, start_time_utc_offset?: unknown) =>
  polarWorkoutsStart({ start_time, start_time_utc_offset }, "Europe/Paris");

it.each([
  ["its own offset", "2026-12-14T18:30:00", 120, "2026-12-14T16:30:00.000Z"],
  ["an offset to the west, the day after in UTC", "2026-12-14T18:30:00", -600, "2026-12-15T04:30:00.000Z"],
  ["an offset of 0, not of the phone", "2026-12-14T18:30:00", 0, "2026-12-14T18:30:00.000Z"],
  ["the greatest offset", "2026-12-14T18:30:00", 840, "2026-12-14T04:30:00.000Z"],
  ["no offset: the phone in winter", "2026-12-14T18:30:00", undefined, "2026-12-14T17:30:00.000Z"],
  ["no offset: the phone in summer", "2026-07-14T18:30:00", null, "2026-07-14T16:30:00.000Z"],
  ["an offset that is none: the phone", "2026-12-14T18:30:00", 841, "2026-12-14T17:30:00.000Z"],
  ["an offset as a text: the phone", "2026-12-14T18:30:00", "120", "2026-12-14T17:30:00.000Z"],
  ["parts of a second", "2026-12-14T18:30:05.2509", 60, "2026-12-14T17:30:05.250Z"],
  ["no seconds", "2026-12-14T18:30", 60, "2026-12-14T17:30:00.000Z"],
])("an exercise starts with %s", (_, time, offset, expected) => {
  expect(start(time, offset)).toBe(expected);
});

it("an exercise without a time that is one has no start", () => {
  for (const time of [undefined, null, 5, "", "yesterday", "2026-12-14", "2026-02-31T18:30:00", "2026-12-14T25:00:00"])
    expect(start(time, 60)).toBeNull();
});
