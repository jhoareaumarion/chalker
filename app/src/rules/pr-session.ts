import type { Day } from "./days";
import type { Decimal } from "./decimal";
import { type LiftStartMax, liftStartMaxIsRecord } from "./lift-start";
import { type Movement, movementIsSeeded, movementKeyOf } from "./movement";
import type { MovementCatalogue, SeedMovement } from "./movement-catalogue";
import { type Beat, beatOf } from "./pr-beat";
import { PRESCRIPTION_DROP_LIFT, PRESCRIPTION_LIFT } from "./renfo-planner";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "./rep-max-record";
import { setEffortViewRounded } from "./set-effort-view";

// The pickers of a PR session and of a Renfo for a lift, and the plan of the first (Prs/Session.cshtml.cs,
// Prs/Renfo.cshtml.cs, Sessions/PrPlan.cshtml.cs of the site): their rules, without the texts.

/** The most lifts of a PR session. */
export const PR_SESSION_MAX_LIFTS = 3;

/** A lift of a picker. */
export interface PickedLift {
  readonly seed: SeedMovement;
  readonly movement: Movement;
}

/** The lifts of the picker of a PR session, in the order of the seed. */
export const prSessionLifts = (movements: readonly Movement[], catalogue: MovementCatalogue): readonly PickedLift[] =>
  catalogue.all
    .filter((seed) => seed.isLift)
    .flatMap((seed) => {
      const key = movementKeyOf(seed.name);
      const movement = movements.find((m) => m.isLift && movementIsSeeded(m) && m.nameKey === key);
      return movement ? [{ seed, movement }] : [];
    });

/** Those of the picker of a Renfo: the lifts that some movements support. */
export const prRenfoLifts = (movements: readonly Movement[], catalogue: MovementCatalogue): readonly PickedLift[] =>
  prSessionLifts(movements, catalogue).filter(({ seed }) => seed.supportedBy.length > 0);

/** The rep counts of a lift that can be attempted: 1 only for one that is dropped. */
export const prSessionRepsOf = (seed: SeedMovement): readonly number[] =>
  seed.drop ? [1] : REP_MAX_RECORD_REP_CHOICES;

/** The rep count chosen on a tile: the one asked for when the lift allows it, else the lowest to retest, else 1. */
export function prSessionRepsChosen(seed: SeedMovement, asked: number | null, toRetest: readonly number[]): number {
  if (asked !== null && prSessionRepsOf(seed).includes(asked)) return asked;
  return toRetest.length > 0 ? Math.min(...toRetest) : 1;
}

/** Whether these lifts make a PR session: 1 to 3 different ones, each at a rep count it allows. */
export const prSessionAccepts = (
  chosen: readonly { readonly seed: SeedMovement; readonly movement: Movement; readonly reps: number }[],
): boolean =>
  chosen.length > 0 &&
  chosen.length <= PR_SESSION_MAX_LIFTS &&
  new Set(chosen.map((c) => c.movement.id)).size === chosen.length &&
  chosen.every((c) => prSessionRepsOf(c.seed).includes(c.reps));

/** What a tile says of a lift: its PR at 1 rep, else at 3, else at 5; else the estimate of its 1RM, or that it has none. */
export function prSessionNote(
  lift: Movement,
  lifts: readonly Movement[],
  records: readonly RepMaxRecord[],
  catalogue: MovementCatalogue,
  today: Day,
): { readonly reps: number; readonly beat: Beat } {
  const notes = REP_MAX_RECORD_REP_CHOICES.map((reps) => ({
    reps,
    beat: beatOf(lift, reps, lifts, records, catalogue, today),
  }));
  return (
    notes.find((n) => n.beat.kind === "pr") ??
    notes[0] ?? { reps: 1, beat: beatOf(lift, 1, lifts, records, catalogue, today) }
  );
}

/** The minutes a lift takes in the plan of a PR session. */
export const prSessionCapMinutes = (seed: SeedMovement, reps: number) => (reps === 1 || seed.drop ? 20 : 15);

/** What a 1RM of a Renfo for a lift is told as: a record at 1 rep, an estimate, or a starting base. */
export type LiftSign = "pr" | "estimate" | "start";

/** The sign of the 1RM a Renfo starts from, and its load as shown: a base as it is, any other to 0.5 kg. */
export function prRenfoSign(max: LiftStartMax): { readonly sign: LiftSign; readonly loadKg: Decimal } {
  if (max.kind === "base") return { sign: "start", loadKg: max.loadKg };
  return { sign: liftStartMaxIsRecord(max) ? "pr" : "estimate", loadKg: setEffortViewRounded(max.loadKg) };
}

/** The share of the 1RM a Renfo loads this lift at, in %. */
export const prRenfoSharePercent = (seed: SeedMovement): number =>
  (seed.drop ? PRESCRIPTION_DROP_LIFT : PRESCRIPTION_LIFT).loadShare.times(100).round(0, "toEven").toInteger();
