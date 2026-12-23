import { Decimal } from "./decimal";

// RenfoPlanner.cs: the prescriptions and the constants that the run and the loads use too. The planner comes with #1153.

/** What a movement of a proposed Renfo is proposed with. */
export interface Prescription {
  readonly sets: number;
  readonly reps: number;
  /** The target goes from `minReps` to `maxReps`. */
  readonly minReps: number;
  readonly maxReps: number;
  /** The load, as a share of the 1RM. */
  readonly loadShare: Decimal;
  readonly restSeconds: number;
  readonly setSeconds: number;
  /** Whether two movements of this prescription can make a superset. */
  readonly superset: boolean;
}

/** The time of one set. */
export const RENFO_PLANNER_SET_SECONDS = 45;

/** The rest between two parts, in which the next one is set up. */
export const RENFO_PLANNER_SETUP_SECONDS = 120;

export const RENFO_PLANNER_WARMUP_SECONDS = 600;

/** The rest after a warm-up set of a lift. */
export const RENFO_PLANNER_LIFT_WARMUP_REST_SECONDS = 90;

/** The seconds a held movement is planned for. */
export const RENFO_PLANNER_HOLD_SECONDS = 30;

export const RENFO_PLANNER_MAX_HOLD_SECONDS = 45;

export const PRESCRIPTION_BASE: Prescription = {
  sets: 4,
  reps: 12,
  minReps: 12,
  maxReps: 15,
  loadShare: Decimal.of("0.65"),
  restSeconds: 90,
  setSeconds: RENFO_PLANNER_SET_SECONDS,
  superset: true,
};

export const PRESCRIPTION_STRENGTH: Prescription = {
  sets: 5,
  reps: 5,
  minReps: 3,
  maxReps: 6,
  loadShare: Decimal.of("0.85"),
  restSeconds: 150,
  setSeconds: 30,
  superset: true,
};

export const PRESCRIPTION_POWER: Prescription = {
  sets: 5,
  reps: 3,
  minReps: 3,
  maxReps: 3,
  loadShare: Decimal.of("0.65"),
  restSeconds: 120,
  setSeconds: 30,
  superset: false,
};

/** The working sets of the lift of a Renfo for its PR. */
export const PRESCRIPTION_LIFT: Prescription = {
  sets: 4,
  reps: 3,
  minReps: 3,
  maxReps: 5,
  loadShare: Decimal.of("0.85"),
  restSeconds: 180,
  setSeconds: 30,
  superset: false,
};

/** The same for a lift that is dropped. */
export const PRESCRIPTION_DROP_LIFT: Prescription = {
  sets: 5,
  reps: 2,
  minReps: 2,
  maxReps: 4,
  loadShare: Decimal.of("0.8"),
  restSeconds: 120,
  setSeconds: 30,
  superset: false,
};

/** `a == b` of two prescriptions: a record of C# compares by value, an object here by reference. */
export const prescriptionEquals = (a: Prescription, b: Prescription) =>
  a.sets === b.sets &&
  a.reps === b.reps &&
  a.minReps === b.minReps &&
  a.maxReps === b.maxReps &&
  a.loadShare.equals(b.loadShare) &&
  a.restSeconds === b.restSeconds &&
  a.setSeconds === b.setSeconds &&
  a.superset === b.superset;

const CARRY = "Farmer carry";

/** The held movements proposed with a load. */
export const RENFO_PLANNER_LOADED_HOLDS: readonly string[] = [CARRY, "Front rack hold", "Overhead hold"];

/** A held movement proposed with a load, by its name. */
export const renfoPlannerIsLoadedHold = (name: string | null) =>
  name !== null && RENFO_PLANNER_LOADED_HOLDS.includes(name);

/** The load of this hold is for each hand. */
export const renfoPlannerIsHeldInEachHand = (name: string | null) => name === CARRY;
