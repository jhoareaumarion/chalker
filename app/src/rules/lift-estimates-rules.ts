import type { Day } from "./days";
import { Decimal } from "./decimal";
import type { LiftEstimate } from "./lift-estimates";
import { type Movement, movementIsSeeded, movementKeyOf } from "./movement";
import { type MovementCatalogue, movementCatalogueFind, type SeedMovement } from "./movement-catalogue";
import { type OneRepMax, oneRepMaxesOf } from "./one-rep-maxes";
import type { RepMaxRecord } from "./rep-max-record";
import { compareText } from "./strings";

// LiftEstimates.cs: the estimate of a lift at a rep count, from the athlete's records (ADR 0045). Own records first, then
// at most one link from another lift, never two in a row.

/** The empty bar, in kg: no estimate is lighter. */
export const LIFT_ESTIMATES_BAR = Decimal.of(20);

const STEP = Decimal.of("2.5");

/** The expected error of a link: a variant of the same lift, the same family, across families, no evidence. */
const A = 0;
const B = 1;
const C = 2;
const D = 3;

/** The lifts whose links have no evidence: never estimated from another lift. */
const NO_LINK = ["sots press", "muscle clean", "hang power snatch", "hip thrust"];

/** The class of each lift of the clean family against the clean; a link inside the family has the worse of its two. */
const FAMILY_CLASS: ReadonlyMap<string, number> = new Map([
  ["clean", A],
  ["squat clean", A],
  ["power clean", A],
  ["hang clean", B],
  ["hang power clean", D],
  ["muscle clean", D],
]);

interface Link {
  readonly ratio: Decimal;
  readonly errorClass: number;
}

/** The links across families, at the low end of their range, in the one direction listed: to = from x ratio. */
const LINKS: readonly (Link & { readonly to: string; readonly from: string })[] = [
  { to: "clean", from: "front squat", ratio: Decimal.of("0.80"), errorClass: C },
  { to: "clean", from: "back squat", ratio: Decimal.of("0.68"), errorClass: C },
  { to: "snatch", from: "clean and jerk", ratio: Decimal.of("0.78"), errorClass: C },
  { to: "snatch", from: "clean", ratio: Decimal.of("0.76"), errorClass: C },
  { to: "overhead squat", from: "snatch", ratio: Decimal.of("1.05"), errorClass: C },
  { to: "thruster", from: "clean and jerk", ratio: Decimal.of("0.90"), errorClass: B },
  { to: "deadlift", from: "back squat", ratio: Decimal.of("1.15"), errorClass: C },
  { to: "back squat", from: "deadlift", ratio: Decimal.of(1).dividedBy(Decimal.of("1.15")), errorClass: C },
  { to: "strict press", from: "push press", ratio: Decimal.of(1).dividedBy(Decimal.of("1.30")), errorClass: B },
  { to: "strict press", from: "bench press", ratio: Decimal.of("0.65"), errorClass: B },
];

/**
 * The load to go on for a lift at a rep count (1, 3 or 5), rounded down to 2.5 kg; null when there is nothing to estimate
 * from, and for a lift whose links have no evidence. `lifts` are the lifts a link may come from, `records` one athlete's,
 * of any lift and rep count; only those made by `asOf` count.
 */
export function liftEstimatesOf(
  lift: Movement,
  reps: number,
  lifts: readonly Movement[],
  records: readonly RepMaxRecord[],
  catalogue: MovementCatalogue,
  asOf: Day,
): LiftEstimate | null {
  const own = ownMax(lift, records, asOf);
  if (own) return { loadKg: down(own.loadKg, reps), from: lift, fromReps: own.record.reps, fromAnotherLift: false };

  const seed = seedOf(lift, catalogue);
  if (!seed || NO_LINK.includes(lift.nameKey)) return null;

  // The smallest error class, then the most recent record, then the lower estimate.
  const [best] = lifts
    .flatMap((from) => {
      const source = from.id === lift.id ? null : seedOf(from, catalogue);
      const link = source && linkOf(seed, source);
      const max = link && ownMax(from, records, asOf);
      return max
        ? [{ from, record: max.record, errorClass: link.errorClass, loadKg: max.loadKg.times(link.ratio) }]
        : [];
    })
    .sort(
      (a, b) =>
        a.errorClass - b.errorClass ||
        compareText(b.record.performedOn, a.record.performedOn) ||
        a.loadKg.compare(b.loadKg),
    );
  return best
    ? { loadKg: down(best.loadKg, reps), from: best.from, fromReps: best.record.reps, fromAnotherLift: true }
    : null;
}

/** A load rounded to the nearest 2.5 kg, never under the empty bar. */
export const liftEstimatesRound = (loadKg: Decimal): Decimal =>
  atLeastTheBar(loadKg.dividedBy(STEP).round(0, "awayFromZero").times(STEP));

const seedOf = (movement: Movement, catalogue: MovementCatalogue): SeedMovement | null =>
  movementIsSeeded(movement) ? movementCatalogueFind(catalogue, movement.nameKey) : null;

/** The 1RM of a lift from its own records: no other lift is involved. */
const ownMax = (lift: Movement, records: readonly RepMaxRecord[], asOf: Day): OneRepMax | null =>
  oneRepMaxesOf(lift.id, records, {}, asOf);

/** The link from a lift to the one estimated; null when it cannot estimate it. */
function linkOf(target: SeedMovement, source: SeedMovement): Link | null {
  const to = movementKeyOf(target.name);
  const from = movementKeyOf(source.name);
  if (target.family !== null && target.family === source.family && target.maxRatio && source.maxRatio) {
    const errorClass = Math.max(FAMILY_CLASS.get(to) ?? C, FAMILY_CLASS.get(from) ?? C);
    return { ratio: target.maxRatio.dividedBy(source.maxRatio), errorClass };
  }
  return LINKS.find((link) => link.to === to && link.from === from) ?? null;
}

/** A 1RM taken back to the rep count (Epley) and rounded down to 2.5 kg, at least the empty bar. */
function down(oneRepMaxKg: Decimal, reps: number): Decimal {
  const loadKg = reps === 1 ? oneRepMaxKg : oneRepMaxKg.times(30).dividedBy(30 + reps);
  return atLeastTheBar(loadKg.dividedBy(STEP).floor().times(STEP));
}

const atLeastTheBar = (loadKg: Decimal) => (loadKg.lessThan(LIFT_ESTIMATES_BAR) ? LIFT_ESTIMATES_BAR : loadKg);
