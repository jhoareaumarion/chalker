import type { Decimal } from "./decimal";
import type { AmrapPart, EmomPart, ForTimePart, PartMovement, SessionPart, StrengthSet, UnitValue } from "./session";

// SessionRun.cs: a step of a run. The steps come with #1154, the end of a run with #1081.

/** A set said done; an effort of a given time; a rest; a part with a text only; a WOD done with the clock of the box. */
export type RunStepKind = "set" | "timed" | "rest" | "free" | "wod";

/** One step of a run. `part`, `line` and `force` are the ones of the session, the same objects. */
export interface RunStep {
  readonly part: SessionPart;
  readonly kind: RunStepKind;
  /** From 1. */
  readonly round: number;
  /** The seconds the step is planned to take. */
  readonly cost: number;
  readonly movementId: string | null;
  /** The name of the movement. */
  readonly movement: string | null;
  readonly reps: number | null;
  readonly loadKg: Decimal | null;
  readonly loadable: boolean;
  readonly seconds: number | null;
  /** The quantities that are neither a load nor a time. */
  readonly others: readonly UnitValue[] | null;
  readonly line: PartMovement | null;
  readonly force: StrengthSet | null;
  readonly pair: boolean;
  readonly betweenParts: boolean;
  readonly maxSeconds: number | null;
  readonly betweenSets: boolean;
}

/** An AMRAP, a For Time or an EMOM: one step of a run, whose score is asked at its end. */
export const sessionRunIsWod = (part: SessionPart): part is AmrapPart | ForTimePart | EmomPart =>
  part.type === "amrap" || part.type === "for_time" || part.type === "emom";
