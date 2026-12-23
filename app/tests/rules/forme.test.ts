import { expect, it } from "vitest";
import { formeOf, formePlace } from "../../src/rules/forme";
import { loadTrendCurrent } from "../../src/rules/trends";
import { ago, loaded, nights, TODAY, workout } from "./watch-data";

// Not compared with the C#: LoadForme of the home page reads its database.

it("is left out before the first done session", () => {
  expect(formeOf([], [], nights(0, 40), TODAY, 3, true)).toBeNull();
  expect(formeOf([loaded(0, { isPlanned: true }), loaded(-1)], [], [], TODAY, 3, true)).toBeNull();
  expect(formeOf([loaded(0)], [], [], TODAY, 3, true)).not.toBeNull();
});

it("reads the sessions and the load, without the nights when no watch app is connected", () => {
  const sessions = [loaded(0), loaded(1), loaded(1), loaded(8), loaded(7, { isPlanned: true }), loaded(-1)];
  const forme = formeOf(sessions, [], nights(0, 40), TODAY, 2, false);
  expect(forme).toMatchObject({ watch: false, reading: null, wait: null, nights: null, providers: [] });
  expect(forme && loadTrendCurrent(forme.load).load).toBe(900);
  const withoutTarget = formeOf(sessions, [], [], TODAY, null, false);
  expect(withoutTarget?.regularity).not.toEqual(forme?.regularity);
  // Two sessions the same day count twice.
  expect(forme?.regularity).toEqual({ target: 2, thisWeek: 3, weeks: [false] });
});

it("reads the bands, or how many nights are missing", () => {
  const active = formeOf([loaded(0)], [], nights(0, 40), TODAY, 2, true);
  expect(active?.reading).not.toBeNull();
  expect(active?.wait).toBeNull();
  expect(active?.nights?.seconds).toHaveLength(7);
  expect(active?.providers).toEqual(["polar", "polar"]);
  const waiting = formeOf([loaded(0)], [], nights(0, 10), TODAY, 2, true);
  expect(waiting?.reading).toBeNull();
  expect(waiting?.wait).toEqual({ nights: 11, provider: "polar" });
  expect(waiting?.providers).toEqual(["polar"]);
});

it("reads no night older than the bands", () => {
  // The nights since 35 days ago are not read: none is left to follow.
  const forme = formeOf([loaded(0)], [], nights(35, 20), TODAY, 2, true);
  expect(forme).toMatchObject({ reading: null, wait: null, nights: null });
  // Two watches gave the same nights: the first name is followed, whatever the older ones.
  const both = [...nights(0, 35), ...nights(0, 60, { provider: "zepp" })];
  expect(formeOf([loaded(0)], [], both, TODAY, 2, true)?.reading?.provider).toBe("polar");
});

it("names the watches that gave a load to the last 5 blocks", () => {
  const untimed = { durationSeconds: null, durationSource: null };
  const sessions = [loaded(1), loaded(34, untimed), loaded(35, untimed)];
  const [typed, first, before] = sessions.map((s) => s.id);
  const workouts = [
    workout("2026-12-21T17:30:00Z", { sessionId: typed ?? null, provider: "typed" }),
    workout("2026-11-18T17:30:00Z", { sessionId: first ?? null, provider: "first" }),
    workout("2026-11-17T17:30:00Z", { sessionId: before ?? null, provider: "before" }),
  ];
  expect(formeOf(sessions, workouts, [], TODAY, 2, false)?.providers).toEqual(["first"]);
  expect(ago(34)).toBe("2026-11-18");
});

it.each([
  [51.9, "under"],
  [52, "in"],
  [64, "in"],
  [64.1, "over"],
] as const)("places %d ms against 52 to 64", (value, place) => {
  expect(formePlace({ value, gap: 0, low: 52, high: 64, deviations: 0 })).toBe(place);
});
