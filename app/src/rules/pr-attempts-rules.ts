import type { Day } from "./days";
import { Decimal } from "./decimal";
import { firstPrSearchLowerBody } from "./first-pr-search";
import type { LiftEstimate } from "./lift-estimates";
import { LIFT_ESTIMATES_BAR, liftEstimatesOf, liftEstimatesRound } from "./lift-estimates-rules";
import type { Movement } from "./movement";
import type { MovementCatalogue, SeedMovement } from "./movement-catalogue";
import type { OneRepMaxSource } from "./one-rep-maxes";
import type { PrAttempt, PrSet, PrSetKind } from "./pr-attempts";
import { prRulesCurrentPr } from "./pr-rules";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "./rep-max-record";
import { repMaxRecordCreate } from "./rep-max-record-rules";
import { type StrengthPart, type StrengthSet, strengthPartLiftIds } from "./session";

// PrAttempts.cs: the sets of one lift for a PR attempt, from the athlete's records on the day of the plan (ADR 0045). Never
// stored. Loads are rounded to 2.5 kg, never under the bar. And from run.js, the loads to lower a failed attempt to.

const STEP = Decimal.of("2.5");

/** The rest before a warm-up set. */
export const PR_ATTEMPTS_WARMUP_REST_SECONDS = 90;

/** The rest before any other set of the open ramp of an estimate or of a first PR. */
export const PR_ATTEMPTS_OPEN_REST_SECONDS = 120;

/** The reps of the first warm-up set of the ramp of an estimate, which tell it from that of a record. */
export const PR_ATTEMPTS_ESTIMATE_FIRST_REPS = 3;

/** The rest before the same load is tried again after a failed attempt. */
export const PR_ATTEMPTS_RETRY_REST_SECONDS = 180;

type Step = Omit<PrSet, "restSeconds">;

/** The sets the plan holds: all but the examples. */
export const prAttemptPlanSets = (attempt: PrAttempt): readonly PrSet[] =>
  attempt.sets.filter((s) => s.kind !== "example");

/** The gain of the target over the PR; null without a PR or without a target. */
export const prAttemptGain = ({ basis, targetKg, referenceKg }: PrAttempt): Decimal | null =>
  basis === "record" && targetKg && referenceKg ? targetKg.minus(referenceKg) : null;

/**
 * Whether a Force part is a PR attempt. Nothing is stored to say it, so its shape does: one lift; warm-up sets, then at
 * least two work sets of the same 1, 3 or 5 reps with rising loads, of which two in a row can be equal but not all.
 */
export function prAttemptsIsAttempt(part: StrengthPart): boolean {
  const sets = part.sets.toSorted((a, b) => a.position - b.position);
  const work = sets.filter((s) => !s.isWarmup);
  const warmups = sets.length - work.length;
  const [first] = work;
  const last = work.at(-1);
  return (
    first !== undefined &&
    last !== undefined &&
    strengthPartLiftIds(part).length === 1 &&
    warmups > 0 &&
    sets.slice(0, warmups).every((s) => s.isWarmup) &&
    REP_MAX_RECORD_REP_CHOICES.some((n) => n === first.reps) &&
    work.every((s) => s.reps === first.reps) &&
    // So there are two of them at least.
    isUnder(first, last) &&
    // A load that is not noted cannot be compared.
    work.every((s, i) => s.loadKg !== null && !isUnder(work[i + 1], s))
  );
}

const isUnder = (a: StrengthSet | undefined, b: StrengthSet) =>
  a?.loadKg != null && b.loadKg !== null && a.loadKg.lessThan(b.loadKg);

/** The attempt at a lift and rep count: from the PR, else from an estimate, else the search of a first PR. */
export function prAttemptsFor(
  lift: Movement,
  seed: SeedMovement,
  reps: number,
  lifts: readonly Movement[],
  records: readonly RepMaxRecord[],
  catalogue: MovementCatalogue,
  asOf: Day,
  newId: () => string,
): PrAttempt {
  const pr = prRulesCurrentPr(
    records.filter((r) => r.movementId === lift.id && r.reps === reps && r.performedOn <= asOf),
  );
  if (pr) return ofRecord(pr, seed, reps);

  const estimate = liftEstimatesOf(lift, reps, lifts, records, catalogue, asOf);
  return estimate ? ofEstimate(lift, estimate, seed, reps, asOf, newId) : firstPr(seed);
}

/** The load to beat a PR with: 2.5 % more, rounded to 2.5 kg, at least 2.5 kg more. */
export function prAttemptsTargetOf(prKg: Decimal): Decimal {
  const rounded = liftEstimatesRound(prKg.times(Decimal.of("1.025")));
  const least = prKg.plus(STEP);
  return rounded.lessThan(least) ? least : rounded;
}

/**
 * The attempt once the athlete changed its sets (ADR 0056). The reference stays; the target is the heaviest work set at the
 * reps attempted that beats the PR, or the first that reaches the estimate, the sets after it being extra; there may be
 * none. The examples of a first-PR search go on from its last set. `flagged` is false when the warm-up feature is off: the
 * warm-up sets are then those lighter than the first attempt proposed.
 */
export function prAttemptsWith(
  proposed: PrAttempt,
  seed: SeedMovement,
  sets: readonly { readonly reps: number; readonly loadKg: Decimal; readonly warmup: boolean }[],
  flagged: boolean,
): PrAttempt {
  const first = proposed.sets.find((s) => s.kind !== "warmup")?.loadKg;
  const last = sets.at(-1);
  if (!first || !last) throw new RangeError("An attempt without a set");
  const changed = sets.map(({ reps, loadKg, warmup }): Step => {
    const isWarmup = flagged ? warmup : loadKg.lessThan(first);
    return { reps, loadKg, kind: isWarmup ? "warmup" : "attempt" };
  });
  if (proposed.basis === "firstPr") {
    const examples = climb(last.loadKg, searchSteps(seed).slice(1), proposed.reps, () => "example");
    return { ...proposed, sets: withRests([...changed, ...examples], OPEN, OPEN) };
  }

  const overPr = proposed.basis === "record";
  const reference = proposed.referenceKg;
  const isTried = (s: Step) => s.kind === "attempt" && s.reps === proposed.reps;
  const reached = changed.filter(
    (s) =>
      isTried(s) && reference !== null && (overPr ? s.loadKg.greaterThan(reference) : !s.loadKg.lessThan(reference)),
  );
  const [target] = overPr ? reached.toSorted((a, b) => b.loadKg.compare(a.loadKg)) : reached;
  const targetKg = target?.loadKg ?? null;
  const at = targetKg ? changed.findIndex((s) => isTried(s) && s.loadKg.equals(targetKg)) : changed.length;
  const told = changed.map((s, i): Step => {
    if (i === at) return { ...s, kind: "target" };
    return i > at && proposed.basis === "estimate" && s.kind === "attempt" ? { ...s, kind: "extra" } : s;
  });
  const rest = overPr ? prAttemptsAttemptRest(seed, proposed.reps) : OPEN;
  return { ...proposed, sets: withRests(told, rest), targetKg };
}

/** The rest before an attempt at a PR with a record behind it. */
export function prAttemptsAttemptRest(seed: SeedMovement, reps: number): number {
  if (seed.drop) return 120;
  return reps === 1 ? 180 : 240;
}

/**
 * The loads to lower a failed attempt to, `lowerings` of run.js: 2.5 % then 5 % less, to 2.5 kg, never under the bar; only
 * those that are lighter, each once.
 */
export function prAttemptsLowerings(
  loadKg: Decimal,
  barKg: Decimal,
): readonly { readonly loadKg: Decimal; readonly percent: Decimal }[] {
  const options = [["0.975", "2.5"] as const, ["0.95", "5"] as const].map(([factor, percent]) => {
    const rounded = loadKg.times(Decimal.of(factor)).dividedBy(STEP).round(0, "awayFromZero").times(STEP);
    return { loadKg: rounded.lessThan(barKg) ? barKg : rounded, percent: Decimal.of(percent) };
  });
  return options.filter(
    (option, i) =>
      option.loadKg.lessThan(loadKg) && options.findIndex((other) => other.loadKg.equals(option.loadKg)) === i,
  );
}

const OPEN = PR_ATTEMPTS_OPEN_REST_SECONDS;

/** The warm-up sets of a PR, in reps and share of the PR, and its attempts but the last, in shares of the target. */
interface Ramp {
  readonly warmups: readonly (readonly [reps: number, share: string])[];
  readonly attempts: readonly string[];
}

const DROP_RAMP: Ramp = {
  warmups: [
    [3, "0.50"],
    [2, "0.70"],
    [1, "0.80"],
    [1, "0.88"],
  ],
  attempts: ["0.94", "0.97"],
};

const SINGLE_RAMP: Ramp = {
  warmups: [
    [5, "0.50"],
    [3, "0.70"],
    [1, "0.85"],
  ],
  attempts: ["0.92", "0.97"],
};

const REPS_RAMP: Ramp = {
  warmups: [
    [5, "0.50"],
    [3, "0.70"],
    [2, "0.85"],
  ],
  attempts: ["0.95"],
};

const shareOf = (loadKg: Decimal, share: string) => liftEstimatesRound(loadKg.times(Decimal.of(share)));

function ofRecord(pr: RepMaxRecord, seed: SeedMovement, reps: number): PrAttempt {
  const targetKg = prAttemptsTargetOf(pr.loadKg);
  const ramp = seed.drop ? DROP_RAMP : reps === 1 ? SINGLE_RAMP : REPS_RAMP;
  const sets: Step[] = [
    ...ramp.warmups.map(([n, share]): Step => ({ reps: n, loadKg: shareOf(pr.loadKg, share), kind: "warmup" })),
    ...ramp.attempts.map((share): Step => ({ reps, loadKg: shareOf(targetKg, share), kind: "attempt" })),
    { reps, loadKg: targetKg, kind: "target" },
  ];
  const source: OneRepMaxSource = reps === 1 ? "recorded" : reps === 3 ? "fromThreeRepMax" : "fromFiveRepMax";
  return {
    basis: "record",
    reps,
    drop: seed.drop,
    sets: withRests(sets, prAttemptsAttemptRest(seed, reps)),
    referenceKg: pr.loadKg,
    targetKg,
    pr,
    estimate: null,
    max: { loadKg: oneRepKg(pr.loadKg, reps), source, record: pr, converted: false },
  };
}

function ofEstimate(
  lift: Movement,
  estimate: LiftEstimate,
  seed: SeedMovement,
  reps: number,
  asOf: Day,
  newId: () => string,
): PrAttempt {
  const { loadKg } = estimate;
  const sets: Step[] = [
    { reps: PR_ATTEMPTS_ESTIMATE_FIRST_REPS, loadKg: shareOf(loadKg, "0.50"), kind: "warmup" },
    { reps: 2, loadKg: shareOf(loadKg, "0.70"), kind: "warmup" },
    { reps: 1, loadKg: shareOf(loadKg, "0.80"), kind: "warmup" },
    { reps, loadKg: shareOf(loadKg, "0.88"), kind: "attempt" },
    { reps, loadKg: shareOf(loadKg, "0.94"), kind: "attempt" },
    { reps, loadKg, kind: "target" },
    { reps, loadKg: shareOf(loadKg, "1.025"), kind: "extra" },
    { reps, loadKg: shareOf(loadKg, "1.05"), kind: "extra" },
  ];
  // The estimate has no record behind it: a stand-in carries its 1RM, which only its load is read from.
  const input = { reps, loadKg, performedOn: asOf, note: null };
  const record = repMaxRecordCreate(lift.id, input, "1970-01-01T00:00:00.000Z", null, false, newId);
  return {
    basis: "estimate",
    reps,
    drop: seed.drop,
    sets: withRests(sets, OPEN),
    referenceKg: loadKg,
    targetKg: loadKg,
    pr: null,
    estimate,
    max: { loadKg: oneRepKg(loadKg, reps), source: "recorded", record, converted: true },
  };
}

/**
 * The search of a first PR: a strength lift from the empty bar for 10 reps, then sets of 3; a lift that is dropped from the
 * empty bar for 3, then singles. The plan holds the first set of the search; the next loads come from the reps in reserve,
 * in the run, so the rest is an example.
 */
function firstPr(seed: SeedMovement): PrAttempt {
  const reps = seed.drop ? 1 : 3;
  const sets: Step[] = [
    { reps: seed.drop ? 3 : 10, loadKg: LIFT_ESTIMATES_BAR, kind: "warmup" },
    ...climb(LIFT_ESTIMATES_BAR, searchSteps(seed), reps, (i) => (i === 0 ? "attempt" : "example")),
  ];
  return {
    basis: "firstPr",
    reps,
    drop: seed.drop,
    sets: withRests(sets, OPEN, OPEN),
    referenceKg: null,
    targetKg: null,
    pr: null,
    estimate: null,
    max: null,
  };
}

/** The kg added from one set of the search to the next, the first from the empty bar. */
function searchSteps(seed: SeedMovement): readonly string[] {
  if (seed.drop) return ["10", "10", "5", "2.5"];
  return firstPrSearchLowerBody(seed) ? ["10", "10", "10", "5", "2.5"] : ["5", "5", "5", "2.5", "2.5"];
}

function climb(
  fromKg: Decimal,
  steps: readonly string[],
  reps: number,
  kindOf: (index: number) => PrSetKind,
): readonly Step[] {
  let loadKg = fromKg;
  return steps.map((step, i) => {
    loadKg = loadKg.plus(Decimal.of(step));
    return { reps, loadKg, kind: kindOf(i) };
  });
}

/** Epley: load x (30 + reps) / 30. */
const oneRepKg = (loadKg: Decimal, reps: number) => (reps === 1 ? loadKg : loadKg.times(30 + reps).dividedBy(30));

/** The rest of each set is that before the next one, by what the next one is; none after the last. */
const withRests = (
  sets: readonly Step[],
  rest: number,
  warmupRest = PR_ATTEMPTS_WARMUP_REST_SECONDS,
): readonly PrSet[] =>
  sets.map(({ reps, loadKg, kind }, i) => {
    const next = sets[i + 1];
    return { reps, loadKg, kind, restSeconds: !next ? 0 : next.kind === "warmup" ? warmupRest : rest };
  });
