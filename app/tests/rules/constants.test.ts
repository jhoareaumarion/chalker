import { KILOGRAMS_MAX } from "../../src/rules/kilograms";
import { QUANTITY_UNITS } from "../../src/rules/quantity";
import * as planner from "../../src/rules/renfo-planner";
import { REP_MAX_RECORD_REP_CHOICES } from "../../src/rules/rep-max-record";
import * as session from "../../src/rules/session";
import * as standards from "../../src/rules/standards";
import * as wearable from "../../src/rules/wearable-record";
import { compare } from "../comparison/compare";

const constants: Record<string, unknown> = {
  Kilograms: { Max: KILOGRAMS_MAX },
  PartMovement: {
    MaxPerPart: session.PART_MOVEMENT_MAX_PER_PART,
    MaxSets: session.PART_MOVEMENT_MAX_SETS,
    MaxReps: session.PART_MOVEMENT_MAX_REPS,
  },
  Prescription: {
    Base: planner.PRESCRIPTION_BASE,
    Strength: planner.PRESCRIPTION_STRENGTH,
    Power: planner.PRESCRIPTION_POWER,
    Lift: planner.PRESCRIPTION_LIFT,
    DropLift: planner.PRESCRIPTION_DROP_LIFT,
  },
  Quantity: { units: QUANTITY_UNITS },
  RenfoPlanner: {
    LiftWarmupRestSeconds: planner.RENFO_PLANNER_LIFT_WARMUP_REST_SECONDS,
    WarmupSeconds: planner.RENFO_PLANNER_WARMUP_SECONDS,
    HoldSeconds: planner.RENFO_PLANNER_HOLD_SECONDS,
    MaxHoldSeconds: planner.RENFO_PLANNER_MAX_HOLD_SECONDS,
    SetSeconds: planner.RENFO_PLANNER_SET_SECONDS,
    SetupSeconds: planner.RENFO_PLANNER_SETUP_SECONDS,
    LoadedHolds: planner.RENFO_PLANNER_LOADED_HOLDS,
  },
  RepMaxRecord: { RepChoices: REP_MAX_RECORD_REP_CHOICES },
  SessionPart: {
    DescriptionMaxLength: session.SESSION_PART_DESCRIPTION_MAX_LENGTH,
    MaxTimes: session.SESSION_PART_MAX_TIMES,
    MaxBlockRounds: session.SESSION_PART_MAX_BLOCK_ROUNDS,
  },
  Standards: {
    BoxCm: standards.STANDARDS_BOX_CM,
    DumbbellKg: standards.STANDARDS_DUMBBELL_KG,
    KettlebellKg: standards.STANDARDS_KETTLEBELL_KG,
    DefaultBoxCm: standards.STANDARDS_DEFAULT_BOX_CM,
    DefaultDumbbellKg: standards.STANDARDS_DEFAULT_DUMBBELL_KG,
    DefaultKettlebellKg: standards.STANDARDS_DEFAULT_KETTLEBELL_KG,
  },
  StrengthPart: { MaxSets: session.STRENGTH_PART_MAX_SETS },
  StrengthSet: { MaxReps: session.STRENGTH_SET_MAX_REPS },
  WearableRecord: {
    Polar: wearable.WEARABLE_RECORD_POLAR,
    Garmin: wearable.WEARABLE_RECORD_GARMIN,
    Workout: wearable.WEARABLE_RECORD_WORKOUT,
    Night: wearable.WEARABLE_RECORD_NIGHT,
  },
};

compare("constants", ({ type }: { type: string }) => constants[type]);
