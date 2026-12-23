import { describe, expect, it } from "vitest";
import { type AutomaticPrsOffer, automaticPrsOffers } from "../../src/rules/automatic-prs";
import { addDays } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { type HomeStrength, homeStrengthOf } from "../../src/rules/home-strength";
import { liftHistoryOf } from "../../src/rules/lift-history";
import { liftStartOf } from "../../src/rules/lift-start";
import { type Movement, movementKeyOf } from "../../src/rules/movement";
import {
  prAttemptsReaderLoad,
  prAttemptsReaderPlanHolding,
  prAttemptsReaderRaisedBy,
} from "../../src/rules/pr-attempts-reader";
import { prOffersAddAll, prOffersInOrder } from "../../src/rules/pr-offers";
import {
  type PickedLift,
  prRenfoLifts,
  prRenfoSharePercent,
  prRenfoSign,
  prSessionAccepts,
  prSessionCapMinutes,
  prSessionLifts,
  prSessionNote,
  prSessionRepsChosen,
  prSessionRepsOf,
} from "../../src/rules/pr-session";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import { retestCandidatesLoad } from "../../src/rules/retest-candidates";
import {
  accessory,
  amrap,
  CREATED,
  line,
  movement,
  movementCatalogue,
  movements,
  newId,
  quantity,
  record,
  session,
  set,
  strength,
} from "../comparison/made-up";

// The rules of the pages of the site that read the database: the C# cannot be called without one, so they have no
// comparison. The rules they call are compared in the tests of their own names.

const TODAY = "2026-12-21";
const before = (days: number) => addDays(TODAY, -days);
const all = [...movements.values()];
const lifts = all.filter((m) => m.isLift);
const squat = movement("Back squat");
const clean = movement("Clean");
const deadlift = movement("Deadlift");

const force = (lift: string, reps: number, kg: number, more = {}) => strength([set(lift, reps, kg, more)]);
const byAthlete = (name: string, more: Partial<Movement> = {}): Movement => ({
  ...squat,
  id: newId(),
  name,
  nameKey: movementKeyOf(name),
  createdByAthleteId: "someone",
  ...more,
});

describe("the PRs to attempt that the pages read", () => {
  const data = {
    sessions: [
      session(before(2), [amrap(600, [line("Back squat", [5], [quantity("kg", 100)])])]),
      session(before(1), [force("Clean", 5, 100), force("Clean", 1, 90)]),
    ],
    records: [
      record("Back squat", 1, 100, before(200)),
      record("Clean", 1, 85, before(200)),
      record("Clean", 3, 50, before(200)),
    ],
    movements: all,
    dismissals: [],
  };

  it("know the lifts that are dropped, and keep one lift when asked", () => {
    const read = prAttemptsReaderLoad(data, movementCatalogue, TODAY);
    expect(read.map((l) => [l.liftId, l.attempts.map((a) => [a.reps, a.estimateKg.toString()])])).toEqual([
      [squat.id, [[1, "115"]]],
      // Dropped: the 5 reps do not count, and there is no 3RM to attempt.
      [clean.id, [[1, "92.5"]]],
    ]);
    expect(prAttemptsReaderLoad(data, movementCatalogue, TODAY, clean.id)).toEqual([read[1]]);
  });

  it("read a lift of an athlete as one that is not dropped, even with the name of one that is", () => {
    const mine = byAthlete("Clean");
    const own = {
      ...data,
      movements: [...all, mine],
      sessions: [session(before(1), [strength([{ ...set("Clean", 5, 100), movementId: mine.id }])])],
      records: [{ ...record("Clean", 1, 80, before(200)), movementId: mine.id }],
    };
    expect(prAttemptsReaderLoad(own, movementCatalogue, TODAY)[0]?.attempts[0]?.estimateKg).toEqual(Decimal.of(115));
  });

  it("leave out what was ignored, a movement that is not a lift, and everything without a record", () => {
    const ignored = { id: "x", movementId: squat.id, reps: 1, estimateKg: Decimal.of(115), createdAt: CREATED };
    expect(
      prAttemptsReaderLoad({ ...data, dismissals: [ignored] }, movementCatalogue, TODAY).map((l) => l.liftId),
    ).toEqual([clean.id]);
    const noLift = all.map((m) => (m.id === squat.id ? { ...m, isLift: false } : m));
    expect(prAttemptsReaderLoad({ ...data, movements: noLift }, movementCatalogue, TODAY).map((l) => l.liftId)).toEqual(
      [clean.id],
    );
    expect(prAttemptsReaderLoad({ ...data, records: [] }, movementCatalogue, TODAY)).toEqual([]);
  });

  it("tell after a save those that a WOD of the session raised, not its Force sets", () => {
    const read = prAttemptsReaderLoad(data, movementCatalogue, TODAY);
    const [wod, forced] = data.sessions;
    expect(prAttemptsReaderRaisedBy(read, wod?.id ?? "")).toEqual([read[0]]);
    expect(prAttemptsReaderRaisedBy(read, forced?.id ?? "")).toEqual([]);
  });
});

describe("the plan that holds a PR to attempt", () => {
  const attempts = prAttemptsReaderLoad(
    {
      sessions: [session(TODAY, [force("Back squat", 5, 100)])],
      records: [record("Back squat", 1, 90, before(200)), record("Back squat", 3, 80, before(200))],
      movements: all,
      dismissals: [],
    },
    movementCatalogue,
    TODAY,
  ).flatMap((l) => l.attempts);
  const plan = (day: string, parts = [force("Back squat", 3, 100)], more = {}) =>
    session(day, parts, { isPlanned: true, ...more });
  const holding = (...plans: ReturnType<typeof plan>[]) =>
    prAttemptsReaderPlanHolding(plans, TODAY, squat.id, attempts);

  it("is the earliest: by the day, the hour, when it was created, then its id", () => {
    const late = plan(before(-1), undefined, { performedAt: "19:00:00", id: "a" });
    const early = plan(before(-1), undefined, {
      performedAt: "07:00:00",
      createdAt: "2026-12-02T00:00:00.000Z",
      id: "b",
    });
    const first = plan(before(-1), undefined, {
      performedAt: "07:00:00",
      createdAt: "2026-12-01T00:00:00.000Z",
      id: "d",
    });
    const twin = { ...first, id: "c" };
    expect(holding(plan(before(-2)), late)).toBe(late);
    expect(holding(late, early)).toBe(early);
    expect(holding(early, first)).toBe(first);
    expect(holding(first, twin)).toBe(twin);
  });

  it("is of today or later, not done, with a work set of the lift at one of the rep counts", () => {
    const today = plan(TODAY);
    expect(holding(today)).toBe(today);
    expect(holding(plan(before(1)))).toBeNull();
    expect(holding(plan(TODAY, undefined, { isPlanned: false }))).toBeNull();
    expect(holding(plan(TODAY, [force("Back squat", 5, 100)]))).toBeNull();
    expect(holding(plan(TODAY, [force("Back squat", 3, 100, { isWarmup: true })]))).toBeNull();
    expect(holding(plan(TODAY, [force("Deadlift", 3, 100)]))).toBeNull();
  });
});

describe("the lifts to retest that the pages read", () => {
  const load = (sessions: ReturnType<typeof session>[], records: RepMaxRecord[], of = all) =>
    retestCandidatesLoad(sessions, records, of, movementCatalogue, TODAY).map((c) => [c.liftId, c.reps, c.lastTrained]);
  const renfo = (lift: Movement, day: string, more = {}) => session(day, [], { plannedLifts: [lift.id], ...more });

  it("count the done Force sets that are not a warm-up, and the Renfo planned for the lift", () => {
    const records = [record("Back squat", 1, 100, before(100))];
    const days = [3, 2, 1].map((d) => session(before(d), [force("Back squat", 5, 80), force("Back squat", 5, 80)]));
    expect(load(days, records)).toEqual([[squat.id, 1, before(1)]]);
    expect(load(days.slice(1), records)).toEqual([]);
    const warm = session(before(1), [force("Back squat", 5, 40, { isWarmup: true })]);
    expect(load([...days.slice(0, 2), warm], records)).toEqual([]);
    expect(load([renfo(squat, before(4))], records)).toEqual([[squat.id, 1, before(4)]]);
  });

  it("do not count a plan, nor a session after today", () => {
    const records = [record("Back squat", 1, 100, before(100))];
    expect(load([renfo(squat, before(4), { isPlanned: true })], records)).toEqual([]);
    expect(load([renfo(squat, before(-1))], records)).toEqual([]);
    expect(load([renfo(squat, TODAY)], records)).toEqual([[squat.id, 1, TODAY]]);
  });

  it("are lifts of the seed, at 1 rep only when dropped", () => {
    const mine = byAthlete("Back squat");
    const records = [
      record("Clean", 1, 80, before(100)),
      record("Clean", 3, 70, before(100)),
      { ...record("Back squat", 1, 100, before(100)), movementId: mine.id },
    ];
    expect(load([renfo(clean, before(4)), renfo(mine, before(4))], records, [...all, mine])).toEqual([
      [clean.id, 1, before(4)],
    ]);
  });
});

describe("the pickers of a PR session and of a Renfo", () => {
  const picked = (name: string): PickedLift => {
    const found = prSessionLifts(all, movementCatalogue).find((l) => l.movement.name === name);
    if (!found) throw new Error(`${name} is not offered`);
    return found;
  };

  it("offer the lifts of the seed, in its order; a Renfo those that something supports", () => {
    const mine = byAthlete("Back squat");
    const offered = prSessionLifts([mine, ...lifts.toReversed()], movementCatalogue);
    expect(offered.map((l) => l.movement)).toEqual(lifts);
    expect(prSessionLifts([mine], movementCatalogue)).toEqual([]);
    const supported = offered.filter((l) => l.seed.supportedBy.length > 0);
    expect(supported.length).toBeGreaterThan(0);
    expect(supported.length).toBeLessThan(offered.length);
    expect(prRenfoLifts(lifts, movementCatalogue)).toEqual(supported);
  });

  it("allow 1, 3 and 5 reps, 1 only for a lift that is dropped", () => {
    const [bench, snatch] = [picked("Bench press").seed, picked("Snatch").seed];
    expect(prSessionRepsOf(bench)).toEqual([1, 3, 5]);
    expect(prSessionRepsOf(snatch)).toEqual([1]);
    expect(prSessionRepsChosen(bench, 5, [3])).toBe(5);
    expect(prSessionRepsChosen(bench, 2, [5, 3])).toBe(3);
    expect(prSessionRepsChosen(bench, null, [])).toBe(1);
    expect(prSessionRepsChosen(snatch, 3, [])).toBe(1);
    expect([prSessionCapMinutes(bench, 1), prSessionCapMinutes(bench, 3), prSessionCapMinutes(snatch, 3)]).toEqual([
      20, 15, 20,
    ]);
  });

  it("accept 1 to 3 different lifts at reps they allow", () => {
    const choose = (...names: string[]) => names.map((name) => ({ ...picked(name), reps: 1 }));
    expect(prSessionAccepts([])).toBe(false);
    expect(prSessionAccepts(choose("Clean", "Bench press", "Deadlift"))).toBe(true);
    expect(prSessionAccepts(choose("Clean", "Bench press", "Deadlift", "Snatch"))).toBe(false);
    expect(prSessionAccepts(choose("Clean", "Clean"))).toBe(false);
    expect(prSessionAccepts([{ ...picked("Bench press"), reps: 3 }])).toBe(true);
    expect(prSessionAccepts([{ ...picked("Bench press"), reps: 2 }])).toBe(false);
    expect(prSessionAccepts([{ ...picked("Snatch"), reps: 3 }])).toBe(false);
  });

  it("say of a lift its PR at 1, else 3, else 5 reps; else the estimate of its 1RM; else nothing", () => {
    const note = (...records: RepMaxRecord[]) => {
      const { reps, beat } = prSessionNote(squat, lifts, records, movementCatalogue, TODAY);
      return [reps, beat.kind, beat.loadKg.toString()];
    };
    const [one, three, five] = [1, 3, 5].map((n) => record("Back squat", n, 100 - n, before(9))) as [
      RepMaxRecord,
      RepMaxRecord,
      RepMaxRecord,
    ];
    expect(note(five, three, one)).toEqual([1, "pr", "99"]);
    expect(note(five, three)).toEqual([3, "pr", "97"]);
    expect(note(five)).toEqual([5, "pr", "95"]);
    expect(note(record("Deadlift", 1, 115, before(9)))).toEqual([1, "estimate", "100"]);
    expect(note()).toEqual([1, "none", "0"]);
  });

  it("tell a record at 1 rep, an estimate and a base apart, with the load as shown", () => {
    const sign = (...records: RepMaxRecord[]) => {
      const max = liftStartOf(movement("Strict press"), lifts, records, movementCatalogue, TODAY, null);
      const told = max && prRenfoSign(max);
      return [told?.sign, told?.loadKg.toString()];
    };
    expect(sign(record("Strict press", 1, "60.25", before(9)))).toEqual(["pr", "60.5"]);
    expect(sign(record("Strict press", 5, 50, before(9)))).toEqual(["estimate", "58.5"]);
    expect(sign(record("Bench press", 1, 100, before(9)))).toEqual(["estimate", "65"]);
    expect(sign()).toEqual(["start", "17.5"]);
  });

  it("load a Renfo at 85 %, 80 % for a lift that is dropped", () => {
    expect(prRenfoSharePercent(picked("Back squat").seed)).toBe(85);
    expect(prRenfoSharePercent(picked("Clean").seed)).toBe(80);
  });
});

describe("the line « Force » of the home page", () => {
  const records = [record("Back squat", 1, 100, before(100)), record("Deadlift", 1, 120, before(200))];
  const source = { sessionId: "s", part: "force" as const, reps: 5, loadKg: Decimal.of(100), on: TODAY };
  const attempt = (reps: number, prKg: number, estimateKg: number) => ({
    reps,
    prKg: Decimal.of(prKg),
    estimateKg: Decimal.of(estimateKg),
    source,
  });
  const attempts = [
    { liftId: squat.id, attempts: [attempt(1, 110, 115), attempt(3, 95, 105)] },
    { liftId: deadlift.id, attempts: [attempt(1, 110, 115)] },
  ];
  const retests = records.map((pr) => ({ liftId: pr.movementId, reps: 1, pr, lastTrained: TODAY }));
  const kind = (strengthLine: HomeStrength | null) => strengthLine?.kind;

  it("is the best PR to attempt first, even with a plan today", () => {
    expect(homeStrengthOf(records, attempts, retests, true, 2, TODAY)).toEqual({
      kind: "attempt",
      liftId: squat.id,
      best: attempts[0]?.attempts[1],
      others: 2,
      retests: 2,
    });
  });

  it("is else the first lift to retest, without a plan today nor offers", () => {
    const retest = { kind: "retest", liftId: squat.id, reps: 1, loadKg: Decimal.of(100), months: 3 };
    expect(homeStrengthOf(records, [], retests, false, 0, TODAY)).toEqual(retest);
    expect(kind(homeStrengthOf(records, [], retests, true, 0, TODAY))).toBe("latest");
    expect(kind(homeStrengthOf(records, [], retests, false, 1, TODAY))).toBe("latest");
  });

  it("is else the latest of the current PRs, by the day then when it was entered; nothing without a record", () => {
    const lighter = record("Deadlift", 1, 110, before(1));
    const later = record("Clean", 3, 70, before(100), { createdAt: "2026-06-01T00:00:00.000Z" });
    const latest = (...of: RepMaxRecord[]) => homeStrengthOf(of, [], [], false, 0, TODAY);
    expect(latest(...records, lighter)).toEqual({
      kind: "latest",
      liftId: squat.id,
      reps: 1,
      loadKg: Decimal.of(100),
    });
    expect(latest(...records, later)).toMatchObject({ liftId: clean.id, reps: 3 });
    const enteredLate = record("Clean", 3, 70, before(150), { createdAt: "2026-06-01T00:00:00.000Z" });
    expect(latest(...records, enteredLate)).toMatchObject({ liftId: squat.id });
    expect(latest()).toBeNull();
    expect(homeStrengthOf([], attempts, retests, false, 0, TODAY)).toBeNull();
  });
});

describe("the history of a lift", () => {
  const first = record("Back squat", 1, 90, before(300));
  const past = record("Back squat", 1, 95, before(200));
  const between = record("Back squat", 1, 92, before(150));
  const current = record("Back squat", 1, 100, before(100));
  const history = (weights: Record<string, number>, ...records: RepMaxRecord[]) =>
    liftHistoryOf(
      records,
      Object.entries(weights).map(([day, kg]) => ({ day, kg: Decimal.of(kg) })),
    );

  it("marks the current PR and the past ones, with their gain", () => {
    const rows = history({}, first, past, between, current);
    expect(rows.map((r) => [r.record, r.isCurrentPr, r.isPastPr, r.gain?.toString() ?? null])).toEqual([
      [current, true, false, "5"],
      [past, false, true, "5"],
      [between, false, false, null],
      [first, false, true, null],
    ]);
    expect(rows.some((r) => r.isBestRatio || r.ratio || r.weightKg)).toBe(false);
  });

  it("names the best ratio when that of the PR is lower or unknown", () => {
    const named = (weights: Record<string, number>, ...records: RepMaxRecord[]) =>
      history(weights, ...records).filter((r) => r.isBestRatio);
    const [day, now] = [past.performedOn, current.performedOn];
    expect(named({ [day]: 70, [now]: 80 }, past, current)).toMatchObject([{ record: past, weightKg: Decimal.of(70) }]);
    expect(named({ [day]: 80 }, past, current)).toMatchObject([{ record: past, ratio: Decimal.of("1.19") }]);
    expect(named({ [day]: 80, [now]: 80 }, past, current)).toEqual([]);
    expect(named({ [day]: 76, [now]: 80 }, past, current)).toEqual([]);
    expect(named({}, past, current)).toEqual([]);
  });

  it("takes the heaviest, then the latest, of equal ratios", () => {
    const same = record("Back squat", 1, 90, before(250));
    const weights = { [first.performedOn]: 60, [same.performedOn]: 60 };
    expect(history(weights, first, same, current).find((r) => r.isBestRatio)?.record).toBe(same);
    const heavier = record("Back squat", 1, 96, before(280));
    const equal = { ...weights, [heavier.performedOn]: 64 };
    expect(history(equal, first, same, heavier, current).find((r) => r.isBestRatio)?.record).toBe(heavier);
  });
});

describe("the page of the PRs found", () => {
  const ids = new Set(lifts.map((l) => l.id));
  const older = session(before(9), [force("Back squat", 1, 100)]);
  const newer = session(before(2), [
    force("Back squat", 1, 110),
    accessory([line("Clean", [1], [quantity("kg", 70)])]),
  ]);
  const morning = session(before(2), [force("Back squat", 1, 105)], { performedAt: "07:00:00" });
  const lighter = session(before(1), [force("Back squat", 1, 90)]);

  it("shows the newest session first, then the order of its sets", () => {
    const told = (offers: readonly AutomaticPrsOffer[]) => offers.map((o) => o.set.loadKg.toString());
    const offers = automaticPrsOffers([newer, older, morning], [], ids);
    expect(told(offers)).toEqual(["100", "105", "110", "70"]);
    expect(told(prOffersInOrder(offers))).toEqual(["110", "70", "105", "100"]);

    const mixed = session(before(1), [
      strength([set("Back squat", 3, 90), set("Back squat", 1, 120), set("Back squat", 3, 95)]),
    ]);
    const ofOne = automaticPrsOffers([mixed], [], ids);
    expect(told(ofOne)).toEqual(["95", "120"]);
    expect(told(prOffersInOrder(ofOne))).toEqual(["120", "95"]);
  });

  it("adds them all from the oldest session: a record added is the PR of the next ones", () => {
    const added = prOffersAddAll([lighter, newer, older, morning], [], "now", ids, newId);
    expect(added.map((r) => [r.sessionId, r.loadKg.toString(), r.notifiedAt])).toEqual([
      [older.id, "100", "now"],
      [morning.id, "105", "now"],
      [newer.id, "110", "now"],
      [newer.id, "70", "now"],
    ]);
  });
});
