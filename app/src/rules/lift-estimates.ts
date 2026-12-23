import type { Decimal } from "./decimal";
import type { Movement } from "./movement";

// LiftEstimates.cs: the data. The estimate comes with #1076.

/** A load to go on for a lift the athlete has no record of at a rep count. */
export interface LiftEstimate {
  readonly loadKg: Decimal;
  /** The lift it comes from: the lift itself when converted from another rep count. */
  readonly from: Movement;
  readonly fromReps: number;
  readonly fromAnotherLift: boolean;
}
