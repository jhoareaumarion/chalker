import { expect, it } from "vitest";
import { nightDrawingDraw, nightDrawingRead, nightDrawingWakeDate } from "../../src/rules/night-drawing";
import { polarNightsKept, polarNightsRead } from "../../src/rules/polar-nights";

// The site has no such rule: Open Wearables reads Polar for it. What is expected is what the site has of such a night.

const sleep = {
  date: "2026-12-15",
  sleep_start_time: "2026-12-14T23:41:30+01:00",
  sleep_end_time: "2026-12-15T07:11:30+01:00",
  total_interruption_duration: 1200,
  heart_rate_samples: { "23:41": 90, "23:46": 60, "00:01": 50, "07:11": 55, "07:12": 99 },
};
const recharge = { date: "2026-12-15", heart_rate_variability_avg: 61, heart_rate_avg: 48 };

const draw = (more: object = {}, given: Record<string, unknown> | null = recharge) => {
  const read = polarNightsRead({ sleep: { ...sleep, ...more }, recharge: given });
  const session = read && nightDrawingRead(read);
  return session && nightDrawingDraw("polar", nightDrawingWakeDate(session, "Europe/Paris"), [session], () => "new");
};

it("draws a night: awake included, the samples during it only, the RMSSD of its recharge", () => {
  expect(draw()).toEqual({
    id: "new",
    provider: "polar",
    wakeDate: "2026-12-15",
    sourceIds: ["2026-12-15"],
    startsAt: "2026-12-14T22:41:30.000Z",
    endsAt: "2026-12-15T06:11:30.000Z",
    durationSeconds: 27_000,
    meanRmssd: 61,
    meanHeartRate: 55, // (60 + 50 + 55) / 3: one is before it fell asleep, one after it woke up
  });
});

it("a night that begins after midnight has its samples on the same day", () => {
  const night = draw({
    sleep_start_time: "2026-12-15T00:30:00+01:00",
    heart_rate_samples: { "00:35": 58, "07:00": 52 },
  });
  expect(night?.meanHeartRate).toBe(55);
});

it("goes without what is not there", () => {
  expect(draw({ heart_rate_samples: undefined })?.meanHeartRate).toBe(48);
  expect(draw({ heart_rate_samples: { noon: 50, "25:00": 50, "01:00": "50", "02:00": null } }, null)).toMatchObject({
    meanHeartRate: null,
    meanRmssd: null,
  });
  expect(draw({}, { heart_rate_variability_avg: "61" })?.meanRmssd).toBeNull();
});

it.each([
  ["no day", { date: undefined }],
  ["a day that is none", { date: "2026-13-45" }],
  ["no start", { sleep_start_time: null }],
  ["no end", { sleep_end_time: 5 }],
  ["an instant without its offset", { sleep_end_time: "2026-12-15T07:11:30" }],
  ["an end before its start", { sleep_end_time: "2026-12-14T07:11:30+01:00" }],
])("%s gives no night", (_, more) => {
  expect(draw(more)).toBeNull();
});

it("reads the archive again, and nothing in what is not of its form", () => {
  expect(polarNightsKept(JSON.stringify({ sleep, recharge }))).toEqual({ sleep, recharge });
  expect(polarNightsKept(JSON.stringify({ sleep }))).toEqual({ sleep, recharge: null });
  for (const other of ["", "[]", "{}", '{"sleep":3}']) expect(polarNightsKept(other)).toBeNull();
});
