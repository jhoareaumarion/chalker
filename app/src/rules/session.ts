import type { BenchmarkLevel } from "./benchmark-catalogue";
import type { Day } from "./days";
import { Decimal } from "./decimal";
import { QUANTITY_UNITS, type QuantityUnit } from "./quantity";
import { RENFO_PLANNER_SET_SECONDS } from "./renfo-planner";

// Session.cs: the data of a session, and what a part says of itself. Nothing here is ever changed in place: a rule that
// changes a session gives a new one.

/** One training session on a date, made of one or more parts. */
export interface Session {
  readonly id: string;
  readonly performedOn: Day;
  /** The time of day as entered, "18:30:00", with no zone. */
  readonly performedAt: string;
  readonly notes: string | null;
  /** How hard the whole session was, 1 to 10; null when not rated, and always for a plan. */
  readonly rpe: number | null;
  /** How long the whole session lasted; null when unknown, and always for a plan. */
  readonly durationSeconds: number | null;
  readonly durationSource: DurationSource | null;
  readonly createdAt: string;
  readonly updatedAt: string;
  /** Planned and not done yet: it has no result and counts nowhere. */
  readonly isPlanned: boolean;
  /** The keys of the skills the plan was proposed for. */
  readonly plannedSkills: readonly string[];
  /** The key of the training area the session was proposed for. */
  readonly areaKey: string | null;
  /** The ids of the lifts a proposed Renfo was made for. */
  readonly plannedLifts: readonly string[];
  readonly remindedBeforeAt: string | null;
  readonly remindedAfterAt: string | null;
  /** The sets as planned, kept when a plan becomes a done session. */
  readonly plannedSets: readonly PlannedSet[];
  /** What was changed of the plan before its run; absent for a plan, and for a run that followed it. Of the app only. */
  readonly adjustment?: PlanAdjustment;
  /** In no particular order: sort by `position`. */
  readonly parts: readonly SessionPart[];
}

/** Lightened, replaced by an active recovery, or lightened in its WODs only. */
export type PlanAdjustment = "lighten" | "recover" | "lightenWod";

/** Where the duration of a session comes from. */
export type DurationSource = "run" | "typed";

/** One set of a plan as it was when the session was done. */
export interface PlannedSet {
  readonly id: string;
  /** The order in which the plan had the sets, from 0. */
  readonly position: number;
  readonly movementId: string;
  readonly reps: number | null;
  /** For a pair, the load of one bell. */
  readonly loadKg: Decimal | null;
  readonly pair: boolean;
  readonly seconds: number | null;
  /** The seconds a loaded hold was really held in the run. */
  readonly heldSeconds: number | null;
  readonly isWarmup: boolean;
  /**
   * On the last set of its movement, the reps the athlete could still have done, 5 for 5 or more; absent without an
   * answer, which is never 0. Of the app only.
   */
  readonly repsInReserve?: number;
}

/** The type of a part, as the database stores it: `PartType` of the C#, and the class of a part. */
export type PartType = SessionPart["type"];

/** Where a part came from: typed, or read from a whiteboard photo. */
export type PartSource = "manual" | "image";

/** One block of a session: `part.type` tells which. */
export type SessionPart = FreeFormPart | AmrapPart | ForTimePart | EmomPart | StrengthPart | AccessoryPart | RestPart;

interface AnyPart {
  readonly id: string;
  /** 0 to 9, unique within the session. */
  readonly position: number;
  /** The workout text as typed; null for a Strength part, for a rest, and for a part described by its lines only. */
  readonly description: string | null;
  readonly sourceKind: PartSource;
  /** How many times the part was done. */
  readonly times: number;
  /** The rounds of each block; null for a part without blocks. Read `sessionPartBlocks` rather than this. */
  readonly blockRounds: readonly number[] | null;
  /** Means something only when `sessionPartCanBeWarmup`. */
  readonly isWarmup: boolean;
  /** The text the part was read from; null for a manual part. */
  readonly sourceText: string | null;
  /** The benchmark this part is an attempt of, with its version; both null for a part that is not one. */
  readonly benchmarkKey: string | null;
  readonly benchmarkVersion: BenchmarkLevel | null;
  /** One entry per set of a line, in no particular order: read `sessionPartLines`. */
  readonly movements: readonly PartMovement[];
}

/** A part with a description only. */
export interface FreeFormPart extends AnyPart {
  readonly type: "free_form";
}

/** Renfo: a text or movement lines, and no score. */
export interface AccessoryPart extends AnyPart {
  readonly type: "accessory";
}

/** A rest between two parts. */
export interface RestPart extends AnyPart {
  readonly type: "rest";
  readonly restSeconds: number;
}

/** As many rounds as possible in a duration. A part of a plan has no score: `rounds` and `extraReps` are null. */
export interface AmrapPart extends AnyPart {
  readonly type: "amrap";
  readonly durationSeconds: number;
  readonly rounds: number | null;
  /** The reps of the last round: the sum of `lastRoundReps` when there is one. */
  readonly extraReps: number | null;
  /** What was done of each line in the last round, in the order of the lines. */
  readonly lastRoundReps: readonly number[] | null;
}

export type ForTimeOutcome = "finished" | "capped";

/** A workout done for time, with an optional cap. A part of a plan has no outcome. */
export interface ForTimePart extends AnyPart {
  readonly type: "for_time";
  readonly timeCapSeconds: number | null;
  readonly outcome: ForTimeOutcome | null;
  /** Only when finished. */
  readonly timeSeconds: number | null;
  /** The reps left to do at the cap; when capped, unless `repsAtCap` is given. */
  readonly repsMissing: number | null;
  /** The reps done at the cap: a capped score from before ADR 0053. */
  readonly repsAtCap: number | null;
}

/** Every minute on the minute: intervals of a fixed length, and one number of reps. */
export interface EmomPart extends AnyPart {
  readonly type: "emom";
  readonly intervalSeconds: number;
  readonly intervalCount: number;
  /** Null for a part of a plan. */
  readonly totalReps: number | null;
}

/** Strength work: the sets of one lift or more. */
export interface StrengthPart extends AnyPart {
  readonly type: "strength";
  /** The search for a first max of a lift. */
  readonly firstPrSearch: boolean;
  /** The time of the whole part: chosen, or estimated from its sets when `setRestSeconds` is given. */
  readonly capSeconds: number | null;
  /** The rest between its sets, when the part is timed by it (ADR 0078); absent for one timed by its duration. */
  readonly setRestSeconds?: number;
  readonly note: string | null;
  /** In no particular order: sort by `position`. */
  readonly sets: readonly StrengthSet[];
}

/** What of a Force part says the sets of a lift: all that the card of a proposed lift reads. */
export interface LiftSets {
  readonly sets: readonly (Pick<StrengthSet, "movementId" | "position" | "reps" | "isWarmup"> & {
    readonly loadKg: Decimal;
  })[];
}

/** One set of a Strength part. */
export interface StrengthSet {
  readonly id: string;
  readonly isWarmup: boolean;
  /** 0 to 19, unique within the part. */
  readonly position: number;
  /** The lift of the set. */
  readonly movementId: string;
  readonly reps: number;
  /** Null for a set whose load is not noted (ADR 0078): it is done, and says nothing of what was lifted. */
  readonly loadKg: Decimal | null;
  /** The athlete chose not to add this set as a record. */
  readonly prDeclined: boolean;
  /** The athlete could not lift it. */
  readonly failed: boolean;
  /** 0 to 5, 5 meaning 5 or more, after a set of the search of a first max; null for any other. */
  readonly repsInReserve: number | null;
  /** The % of 1RM the set was prescribed at; null for a set entered by its load. */
  readonly prescribedPercent: number | null;
}

/** What a movement can be asked for as many as possible of. */
export type MaxUnit = "reps" | "cal" | "m";

/** One set of a movement line of a part. The sets of a line share its `position` and its movement. */
export interface PartMovement {
  readonly id: string;
  /** The line, from 0. */
  readonly position: number;
  /** The set within the line, from 0. */
  readonly setPosition: number;
  readonly movementId: string;
  readonly isWarmup: boolean;
  /** The line is done once, before the rounds of an AMRAP. */
  readonly isBuyIn: boolean;
  /** How long the movement lasts in an EMOM whose movements are done in turn; null in any other part. */
  readonly intervalSeconds: number | null;
  /** The block of the line, from 0; 0 in a part without blocks. */
  readonly block: number;
  readonly reps: number | null;
  /** The athlete chose not to add this set as a record. */
  readonly prDeclined: boolean;
  /** The length of this set of a rest line; null on any other line. */
  readonly restSeconds: number | null;
  /**
   * As many as possible is asked of it, in this unit; the same on every set of a line. A max of reps alone in an AMRAP
   * need not say it: read `amrapPartMaxUnit`.
   */
  readonly maxUnit?: MaxUnit;
  /** At most one per unit, in no particular order: read `partMovementOrderedQuantities`. */
  readonly quantities: readonly LineQuantity[];
}

/**
 * A set of max reps of a Renfo: its reps are those done, null until they are said. Every set of its line is one.
 */
export const partMovementIsMaxSet = (part: SessionPart, set: PartMovement): boolean =>
  part.type === "accessory" && set.maxUnit === "reps";

/** A unit and a value on a movement line: 25 kg, 500 m. */
export interface LineQuantity {
  readonly id: string;
  readonly unit: QuantityUnit;
  /** For a pair, the load of one bell. */
  readonly value: Decimal;
  /** One bell in each hand; only on a load. */
  readonly pair: boolean;
}

/** A block of a part: its lines, each as its sets in order, done for a number of rounds. */
export interface PartBlock {
  readonly rounds: number;
  readonly lines: readonly PartLine[];
}

/** A movement line: its sets in order, one at least. */
export type PartLine = readonly [PartMovement, ...PartMovement[]];

export const SESSION_PART_DESCRIPTION_MAX_LENGTH = 2000;

/** The most times a part can be repeated. */
export const SESSION_PART_MAX_TIMES = 10;

export const SESSION_PART_MAX_BLOCK_ROUNDS = 99;

/** The most lines of a part. */
export const PART_MOVEMENT_MAX_PER_PART = 15;

/** The most sets of a line. */
export const PART_MOVEMENT_MAX_SETS = 20;

export const PART_MOVEMENT_MAX_REPS = 999;

export const STRENGTH_PART_MAX_SETS = 20;

export const STRENGTH_SET_MAX_REPS = 100;

/** The movement lines in order, each as its sets in order. */
export function sessionPartLines(part: SessionPart): readonly PartLine[] {
  const lines = new Map<number, [PartMovement, ...PartMovement[]]>();
  for (const set of part.movements.toSorted((a, b) => a.position - b.position || a.setPosition - b.setPosition)) {
    const line = lines.get(set.position);
    if (line) line.push(set);
    else lines.set(set.position, [set]);
  }
  return [...lines.values()];
}

/** The lines by block. A part without blocks is one block: done `times` times for a Renfo, once for any other. */
export function sessionPartBlocks(part: SessionPart): readonly PartBlock[] {
  const lines = sessionPartLines(part);
  return (
    part.blockRounds?.map((rounds, block) => ({ rounds, lines: lines.filter(([set]) => set.block === block) })) ?? [
      { rounds: part.type === "accessory" ? part.times : 1, lines },
    ]
  );
}

/** How many times a line is done in a Renfo: the rounds of its block, or `times` without blocks. */
export const sessionPartRoundsOf = (part: SessionPart, line: PartMovement) =>
  part.blockRounds?.[line.block] ?? part.times;

/** Only a Strength or a Renfo part, and their sets, can be a warm-up. */
export const sessionPartCanBeWarmup = (part: SessionPart) => part.type === "strength" || part.type === "accessory";

/** Whether an AMRAP, a For Time or an EMOM has its score. */
export function sessionPartHasScore(part: SessionPart): boolean {
  switch (part.type) {
    case "amrap":
      return part.rounds !== null;
    case "for_time":
      return part.outcome !== null;
    case "emom":
      return part.totalReps !== null;
    default:
      return false;
  }
}

/** The rounds come after a buy-in. */
export const amrapPartHasBuyIn = (part: AmrapPart) => part.movements.some((m) => m.isBuyIn);

/**
 * What the score of an AMRAP counts when its rounds are a single movement in max; null otherwise. A line that says no
 * unit is in max reps when it has nothing that counts and no text goes with it: those logged before ADR 0071, those of
 * the site, and those made since.
 */
export function amrapPartMaxUnit(part: AmrapPart): MaxUnit | null {
  const [only, ...others] = part.movements.filter((m) => !m.isBuyIn);
  if (!only || others.length > 0 || (part.rounds !== null && part.rounds !== 0)) return null;
  if (only.maxUnit) return only.maxUnit;
  const isSilent = only.restSeconds === null && partMovementCount(only.reps, only.quantities) === 0;
  return part.description === null && isSilent ? "reps" : null;
}

/** The rounds are a single movement in max reps: the score is a number of reps. */
export const amrapPartIsMaxReps = (part: AmrapPart): boolean => amrapPartMaxUnit(part) === "reps";

export const emomPartTotalSeconds = (part: EmomPart) => part.intervalSeconds * part.intervalCount;

/** The movements follow one another, each for its duration, and start again until the total is reached. */
export const emomPartInTurn = (part: EmomPart) => part.movements.some((m) => m.intervalSeconds !== null);

/** The durations are said only when one of them is not a minute. */
export const emomPartShowsIntervals = (part: EmomPart) =>
  part.movements.some((m) => m.intervalSeconds !== null && m.intervalSeconds !== 60);

/** The lifts of the part, in the order of their first set. */
export const strengthPartLiftIds = (part: StrengthPart): readonly string[] => [
  ...new Set(part.sets.toSorted((a, b) => a.position - b.position).map((s) => s.movementId)),
];

/** The sets of one lift, in order. */
export const strengthPartSetsOf = (part: StrengthPart, liftId: string): readonly StrengthSet[] =>
  part.sets.filter((s) => s.movementId === liftId).toSorted((a, b) => a.position - b.position);

/**
 * The score: the heaviest load of each lift, in the order of the lifts; 0 when every set failed, null when no set that was
 * lifted has a load.
 */
export const strengthPartHeaviest = (
  part: StrengthPart,
): readonly { readonly liftId: string; readonly loadKg: Decimal | null }[] =>
  strengthPartLiftIds(part).map((liftId) => {
    const lifted = strengthPartSetsOf(part, liftId).filter((s) => !s.failed);
    return { liftId, loadKg: lifted.length === 0 ? Decimal.of(0) : heaviestOf(lifted) };
  });

/** Null when no set has a load. */
const heaviestOf = (sets: readonly StrengthSet[]): Decimal | null =>
  sets.reduce<Decimal | null>((most, { loadKg }) => (loadKg && !most?.greaterThan(loadKg) ? loadKg : most), null);

/** How long a part timed by the rest between its sets lasts (ADR 0078): the rests, and the time of each set. */
export const strengthPartEstimatedSeconds = (sets: number, restSeconds: number): number =>
  Math.min(
    STRENGTH_PART_MAX_SECONDS,
    Math.max(0, sets - 1) * restSeconds + Math.max(1, sets) * RENFO_PLANNER_SET_SECONDS,
  );

const STRENGTH_PART_MAX_SECONDS = 120 * 60;

/** Sets of the same reps that follow one another. */
export interface SetGroup {
  readonly count: number;
  readonly reps: number;
  /** The load of every set, else the heaviest that was lifted; null when it is not known. */
  readonly loadKg: Decimal | null;
  readonly warmup: boolean;
  /** Every set failed. */
  readonly failed: boolean;
  readonly percent: number | null;
  /** Its sets in order, when their loads differ or some of them failed; absent when they are all alike. */
  readonly loads?: readonly SetLoad[];
}

export interface SetLoad {
  /** Null when it is not noted. */
  readonly loadKg: Decimal | null;
  readonly failed: boolean;
}

export const loadsAreEqual = (a: Decimal | null, b: Decimal | null) => (a && b ? a.equals(b) : a === b);

/**
 * The sets of a lift, grouped with those that follow them with the same reps, % and warm-up mark (ADR 0078). With `asSite`,
 * for the comparison with the C#, only sets with the same load and result are together. Without `withWarmups` the
 * warm-up mark is not read.
 */
export function strengthPartGroupedSets(
  part: StrengthPart,
  liftId: string,
  withWarmups = true,
  asSite = false,
): readonly SetGroup[] {
  const groups: StrengthSet[][] = [];
  const isSame = (a: StrengthSet, b: StrengthSet) => loadsAreEqual(a.loadKg, b.loadKg) && a.failed === b.failed;
  for (const set of strengthPartSetsOf(part, liftId)) {
    const last = groups.at(-1);
    const [first] = last ?? [];
    const together =
      first !== undefined &&
      first.reps === set.reps &&
      (!withWarmups || first.isWarmup === set.isWarmup) &&
      first.prescribedPercent === set.prescribedPercent &&
      (!asSite || isSame(first, set));
    if (together) last?.push(set);
    else groups.push([set]);
  }
  return groups.flatMap((sets) => {
    const [first] = sets;
    if (!first) return [];
    const { reps, prescribedPercent: percent } = first;
    const group = { count: sets.length, reps, warmup: withWarmups && first.isWarmup, percent };
    if (sets.every((set) => isSame(set, first))) return [{ ...group, loadKg: first.loadKg, failed: first.failed }];
    const lifted = sets.filter((set) => !set.failed);
    const loads = sets.map(({ loadKg, failed }) => ({ loadKg, failed }));
    return [{ ...group, loadKg: heaviestOf(lifted), failed: lifted.length === 0, loads }];
  });
}

const UNIT_ORDER = QUANTITY_UNITS.map((u) => u.unit);

/** The quantities of a set in the order of `QUANTITY_UNITS`. */
export const partMovementOrderedQuantities = (set: PartMovement): readonly LineQuantity[] =>
  set.quantities.toSorted((a, b) => UNIT_ORDER.indexOf(a.unit) - UNIT_ORDER.indexOf(b.unit));

/** A unit and its value, where the C# has a tuple: a quantity of a benchmark or of a step of a run. */
export interface UnitValue {
  readonly unit: QuantityUnit;
  readonly value: Decimal;
}

/**
 * What one set counts in a score: its calories, metres or seconds when it is in one of those units, rounded down; else
 * its reps; else 0, as a rest line.
 */
export function partMovementCount(reps: number | null, quantities: readonly UnitValue[]): number {
  const quantity = counted(quantities);
  if (!quantity) return reps ?? 0;
  return (quantity.unit === "minute" ? quantity.value.times(60) : quantity.value).toInteger();
}

/** The unit a set is counted in, seconds for minutes; null when it counts its reps. */
export function partMovementCountedUnit(quantities: readonly UnitValue[]): QuantityUnit | null {
  const unit = counted(quantities)?.unit ?? null;
  return unit === "minute" ? "second" : unit;
}

/** The units a set counts instead of its reps, in the order one is picked. */
const COUNTED_UNITS = ["cal", "m", "second", "minute"] as const;

function counted(quantities: readonly UnitValue[]): UnitValue | null {
  for (const unit of COUNTED_UNITS) {
    const quantity = quantities.find((q) => q.unit === unit);
    if (quantity?.value.greaterThan(0)) return quantity;
  }
  return null;
}
