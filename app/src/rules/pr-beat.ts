import type { Day } from "./days";
import { Decimal } from "./decimal";
import type { LiftEstimate } from "./lift-estimates";
import { liftEstimatesOf } from "./lift-estimates-rules";
import type { Movement } from "./movement";
import type { MovementCatalogue } from "./movement-catalogue";
import { prRulesCurrentPr } from "./pr-rules";
import type { RepMaxRecord } from "./rep-max-record";

// PrBeat.cs of the site: what an athlete has to beat on a lift at a rep count, for a PR session (ADR 0045).

/** The athlete's record at that rep count, an estimate, or nothing to go on. */
export type BeatKind = "pr" | "estimate" | "none";

export interface Beat {
  readonly kind: BeatKind;
  /** 0 when there is nothing to go on. */
  readonly loadKg: Decimal;
  /** The day of the PR. */
  readonly date: Day | null;
  readonly estimate: LiftEstimate | null;
}

export function beatOf(
  lift: Movement,
  reps: number,
  lifts: readonly Movement[],
  records: readonly RepMaxRecord[],
  catalogue: MovementCatalogue,
  today: Day,
): Beat {
  const pr = prRulesCurrentPr(
    records.filter((r) => r.movementId === lift.id && r.reps === reps && r.performedOn <= today),
  );
  if (pr) return { kind: "pr", loadKg: pr.loadKg, date: pr.performedOn, estimate: null };

  const estimate = liftEstimatesOf(lift, reps, lifts, records, catalogue, today);
  return estimate
    ? { kind: "estimate", loadKg: estimate.loadKg, date: null, estimate }
    : { kind: "none", loadKg: Decimal.of(0), date: null, estimate: null };
}
