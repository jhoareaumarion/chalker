import type { Decimal } from "./decimal";
import type { QuantityUnit } from "./quantity";

// BenchmarkPrescription.cs: what a part changes against its benchmark. The comparison comes with #1079.

export type PrescriptionChange =
  | "duration"
  | "timeCap"
  | "intervalSeconds"
  | "intervalCount"
  | "times"
  | "movement"
  | "sets"
  | "reps"
  | "quantity"
  | "lineAdded"
  | "lineRemoved";

/** One field of a part that is not what its version prescribes. */
export interface PrescriptionDifference {
  readonly change: PrescriptionChange;
  /** The line of the part for an added one, else of the version; -1 for a field of the part. */
  readonly line: number;
  /** The name of the movement of the version, or of the part for an added line. */
  readonly movement: string | null;
  /** The value of the version, when there is one to tell. */
  readonly prescribed: Decimal | null;
  /** With a change of quantity. */
  readonly unit: QuantityUnit | null;
}
