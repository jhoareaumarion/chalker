import type { Decimal } from "./decimal";
import type { LiftEstimate } from "./lift-estimates";
import type { OneRepMax } from "./one-rep-maxes";
import type { RepMaxRecord } from "./rep-max-record";

// PrAttempts.cs: the data. The sets of an attempt come with #1076.

export type PrSetKind = "warmup" | "attempt" | "target" | "extra" | "example";

export interface PrSet {
  readonly reps: number;
  readonly loadKg: Decimal;
  readonly kind: PrSetKind;
  /** The rest before the next set; 0 after the last. */
  readonly restSeconds: number;
}

/** Where the sets come from: a PR, an estimate, nothing, or the starting base of a Renfo. */
export type PrBasis = "record" | "estimate" | "firstPr" | "start";

/** The suggestion for one lift. */
export interface PrAttempt {
  readonly basis: PrBasis;
  readonly reps: number;
  readonly drop: boolean;
  readonly sets: readonly PrSet[];
  /** The PR or the estimate. */
  readonly referenceKg: Decimal | null;
  /** The load that would be a PR. */
  readonly targetKg: Decimal | null;
  readonly pr: RepMaxRecord | null;
  readonly estimate: LiftEstimate | null;
  /** The 1RM the effort of the sets is told against. */
  readonly max: OneRepMax | null;
}
