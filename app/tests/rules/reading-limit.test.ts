import { expect, it } from "vitest";
import { readingLimit, readingLimitMissed } from "../../src/rules/reading-limit";

// The dates of the mockup (#1127), docs/ui-design/mockups/connecter-appli-ecrans.html.

const PARIS = "Europe/Paris";

it("warns 21 days after the last reading of Polar, a week before the first night is lost", () => {
  expect(readingLimit("polar", "2026-12-16T07:00:00.000Z", PARIS)).toEqual({
    warnOn: "2027-01-06",
    before: "2027-01-13",
  });
  // On the clock of the phone, it was the 17th.
  expect(readingLimit("polar", "2026-12-16T23:30:00.000Z", PARIS)?.before).toBe("2027-01-14");
});

it("says nothing of a brand that keeps everything, nor before the first reading", () => {
  expect(readingLimit("withings", "2026-12-16T07:00:00.000Z", PARIS)).toBeNull();
  expect(readingLimit("polar", null, PARIS)).toBeNull();
  const late = new Date("2027-06-01T07:00:00Z");
  expect(readingLimitMissed("withings", "2026-12-16T07:00:00.000Z", late, PARIS)).toBeNull();
  expect(readingLimitMissed("polar", null, late, PARIS)).toBeNull();
});

it("names the days that a reading comes too late for, from the day it said", () => {
  const missed = (now: string) =>
    readingLimitMissed("polar", "2026-11-03T07:00:00.000Z", new Date(`${now}T07:00:00Z`), PARIS);
  expect(missed("2026-11-30")).toBeNull();
  expect(missed("2026-12-01")).toEqual({ from: "2026-11-03", to: "2026-11-03" });
  expect(missed("2026-12-25")).toEqual({ from: "2026-11-03", to: "2026-11-27" });
});
