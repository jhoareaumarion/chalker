import { describe, expect, it } from "vitest";
import type { MatchedSession } from "../../src/rules/workout-matching";
import {
  mayAwaitWorkout,
  workoutQueriesProposed,
  workoutQueriesRun,
  workoutQueriesUnlinked,
  workoutQueriesWindow,
} from "../../src/rules/workout-queries";
import { ago, TODAY, workout } from "./watch-data";

// Not compared with the C#: WorkoutQueries.cs reads its database.

const PARIS = "Europe/Paris";

const session = (id: string, daysAgo: number, performedAt = "18:30:00", more: Partial<MatchedSession> = {}) => ({
  id,
  performedOn: ago(daysAgo),
  performedAt,
  durationSeconds: 3600,
  isPlanned: false,
  ...more,
});

it("reads two days on each side, from midnight to midnight for the athlete", () => {
  expect(workoutQueriesWindow("2026-12-10", "2026-12-12", PARIS)).toEqual({
    from: "2026-12-08",
    to: "2026-12-14",
    after: "2026-12-07T23:00:00.000Z",
    before: "2026-12-14T23:00:00.000Z",
  });
});

describe("the workouts proposed", () => {
  const own = workout("2026-12-22T17:35:00Z", { id: "own" });

  it("gives each session its workout, for the days asked only", () => {
    const yesterday = workout("2026-12-21T17:35:00Z", { id: "yesterday" });
    const sessions = [session("a", 0), session("b", 1)];
    expect(workoutQueriesProposed(sessions, [own, yesterday], ago(1), TODAY, PARIS)).toEqual({ a: own, b: yesterday });
    expect(workoutQueriesProposed(sessions, [own, yesterday], TODAY, TODAY, PARIS)).toEqual({ a: own });
    expect(workoutQueriesProposed(sessions, [own, yesterday], ago(1), ago(1), PARIS)).toEqual({ b: yesterday });
    expect(workoutQueriesProposed([], [own], TODAY, TODAY, PARIS)).toEqual({});
  });

  it("lets a closer session of another day take a workout", () => {
    const night = workout("2026-12-21T23:05:00Z", { id: "night" });
    const sessions = [session("late", 1, "22:30:00", { durationSeconds: 7200 }), session("early", 0, "00:10:00")];
    expect(workoutQueriesProposed(sessions, [night], ago(1), ago(1), PARIS)).toEqual({});
    expect(workoutQueriesProposed(sessions.slice(0, 1), [night], ago(1), ago(1), PARIS)).toEqual({ late: night });
  });

  it("reads the sessions and the workouts of the window only", () => {
    // Lasting 3 days, it would reach the workout.
    const long = session("long", 3, "18:30:00", { durationSeconds: 3 * 86_400 });
    expect(workoutQueriesProposed([long], [own], ago(3), TODAY, PARIS)).toEqual({ long: own });
    expect(workoutQueriesProposed([long], [own], ago(3), ago(3), PARIS)).toEqual({});
  });

  it("stops at the midnights of the window", () => {
    // From 20 December at 0:00 in Paris to the end of the 24th, for sessions that last for days.
    const lasting = session("a", 0, "18:30:00", { durationSeconds: 5 * 86_400 });
    const from = (startsAt: string, endsAt: string) =>
      workoutQueriesProposed([lasting], [workout(startsAt, { endsAt })], TODAY, TODAY, PARIS);
    expect(Object.keys(from("2026-12-19T23:00:00Z", "2026-12-22T18:00:00Z"))).toEqual(["a"]);
    expect(Object.keys(from("2026-12-19T22:59:59Z", "2026-12-22T18:00:00Z"))).toEqual([]);
    expect(Object.keys(from("2026-12-24T23:00:00Z", "2026-12-24T23:30:00Z"))).toEqual(["a"]);
    expect(Object.keys(from("2026-12-24T23:00:01Z", "2026-12-24T23:30:00Z"))).toEqual([]);
    // Of a day further, a session takes nothing, however close.
    const early = workout("2026-12-19T23:10:00Z", { endsAt: "2026-12-22T18:00:00Z" });
    const late = workout("2026-12-24T22:50:00Z");
    const beyond = [session("before", 3, "23:50:00"), session("after", -3, "00:01:00")];
    expect(workoutQueriesProposed([lasting, ...beyond], [early], TODAY, TODAY, PARIS)).toEqual({ a: early });
    expect(workoutQueriesProposed([lasting, ...beyond], [late], TODAY, TODAY, PARIS)).toEqual({ a: late });
  });

  it("knows a linked workout wherever it starts", () => {
    const linked = workout("2026-11-01T17:35:00Z", { id: "linked", sessionId: "a" });
    expect(workoutQueriesProposed([session("a", 0)], [own, linked], TODAY, TODAY, PARIS)).toEqual({});
    const other = { ...linked, sessionId: "other" };
    expect(workoutQueriesProposed([session("a", 0)], [own, other], TODAY, TODAY, PARIS)).toEqual({ a: own });
  });

  it("prefers a workout with its zones within the same minute", () => {
    const zones = workout("2026-12-22T17:35:10Z", { id: "zones", provider: "garmin", zoneSeconds: [1, 1, 1, 1, 1] });
    expect(workoutQueriesProposed([session("a", 0)], [own, zones], TODAY, TODAY, PARIS)).toEqual({ a: zones });
  });
});

describe("the workout of a run", () => {
  const own = workout("2026-12-22T17:35:00Z", { id: "own" });
  const plan = session("plan", 0, "08:00:00", { isPlanned: true });
  const run = (from: string, to: string, workouts = [own]) =>
    workoutQueriesRun("plan", new Date(from), new Date(to), [plan], workouts, PARIS);

  it("is the one of the plan done as it was run", () => {
    expect(run("2026-12-22T17:33:40Z", "2026-12-22T18:30:00Z")).toBe(own);
    expect(run("2026-12-22T10:00:00Z", "2026-12-22T11:00:00Z")).toBeNull();
  });

  it("takes the place of the session, even one done before at another time", () => {
    const morning = workout("2026-12-22T07:00:00Z", { id: "morning" });
    const done = session("plan", 0, "08:00:00");
    const [from, to] = [new Date("2026-12-22T17:33:40Z"), new Date("2026-12-22T18:30:00Z")];
    expect(workoutQueriesRun("plan", from, to, [done], [morning, own], PARIS)).toBe(own);
  });

  it("starts on the minute", () => {
    // From 18:33:00 to 18:33:20, and the margin: to 19:03:20, 20 seconds before the end of the run.
    const late = workout("2026-12-22T18:03:19Z", { id: "late" });
    const later = workout("2026-12-22T18:03:20Z", { id: "later" });
    expect(run("2026-12-22T17:33:40Z", "2026-12-22T17:34:00.900Z", [late])).toBe(late);
    expect(run("2026-12-22T17:33:40Z", "2026-12-22T17:34:00.900Z", [later])).toBeNull();
  });

  it("lasts two hours when its times say nothing", () => {
    const late = workout("2026-12-22T19:50:00Z", { id: "late" });
    expect(run("2026-12-22T17:30:00Z", "2026-12-22T17:30:00Z", [late])).toBe(late);
    expect(run("2026-12-22T17:30:00Z", "2026-12-22T18:30:00Z", [late])).toBeNull();
    expect(run("2026-12-22T17:30:00Z", "2026-12-23T17:30:00Z", [late])).toBe(late);
    const next = workout("2026-12-23T10:00:00Z", { id: "next" });
    expect(run("2026-12-22T17:30:00Z", "2026-12-23T17:30:00Z", [next])).toBe(next);
    expect(run("2026-12-22T17:30:00Z", "2026-12-23T17:30:01Z", [next])).toBeNull();
  });
});

it("lists the workouts of the last 30 days without a session, newest first", () => {
  const now = new Date("2026-12-22T12:00:00Z");
  const all = [
    workout("2026-11-22T12:00:00Z", { id: "limit" }),
    workout("2026-11-22T11:59:59Z", { id: "old" }),
    workout("2026-12-20T17:00:00Z", { id: "b" }),
    workout("2026-12-20T17:00:00Z", { id: "a" }),
    workout("2026-12-21T17:00:00Z", { id: "linked", sessionId: "x" }),
    workout("2026-12-21T18:00:00Z", { id: "new" }),
  ];
  expect(workoutQueriesUnlinked(all, now).map((w) => w.id)).toEqual(["new", "a", "b", "limit"]);
});

it("may still get the workout of a done session of the last 30 days", () => {
  expect(mayAwaitWorkout(session("a", 30), false, TODAY)).toBe(true);
  expect(mayAwaitWorkout(session("a", 31), false, TODAY)).toBe(false);
  expect(mayAwaitWorkout(session("a", 0), true, TODAY)).toBe(false);
  expect(mayAwaitWorkout(session("a", 0, "00:00:00"), false, TODAY)).toBe(false);
  expect(mayAwaitWorkout(session("a", 0, "08:00:00", { isPlanned: true }), false, TODAY)).toBe(false);
});
