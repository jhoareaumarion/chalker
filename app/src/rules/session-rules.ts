import { type Benchmark, type BenchmarkLevel, benchmarkFits } from "./benchmark-catalogue";
import type { Day } from "./days";
import type { Decimal } from "./decimal";
import { FIRST_PR_SEARCH_MAX_RESERVE } from "./first-pr-search";
import type { Movements } from "./movement";
import type { QuantityUnit } from "./quantity";
import type {
  AccessoryPart,
  AmrapPart,
  EmomPart,
  ForTimePart,
  FreeFormPart,
  LineQuantity,
  MaxUnit,
  PartMovement,
  PlannedSet,
  RestPart,
  Session,
  SessionPart,
  StrengthPart,
  StrengthSet,
} from "./session";
import { strengthPartEstimatedSeconds } from "./session";
import type { SessionInputValid } from "./session-input";
import { sessionRunSteps } from "./session-run-steps";
import type { Skill } from "./skill-catalogue";

// Session.cs: how a session and its parts are made, and what changes them. Each rule gives a changed copy. Where the C#
// answers false because it refuses the change, the answer is null.

export const SESSION_NOTES_MAX_LENGTH = 2000;

export const SESSION_MIN_RPE = 1;

export const SESSION_MAX_RPE = 10;

/** The longest duration typed or timed: a day. */
export const SESSION_MAX_DURATION_SECONDS = 86_400;

export const PART_MOVEMENT_MIN_INTERVAL_SECONDS = 10;

export const PART_MOVEMENT_MAX_INTERVAL_SECONDS = 600;

/** The shortest and longest rest of a line, or between two parts: 0:05 to 30:00. */
export const PART_MOVEMENT_MIN_REST_SECONDS = 5;

export const PART_MOVEMENT_MAX_REST_SECONDS = 1800;

export const STRENGTH_PART_NOTE_MAX_LENGTH = 300;

/** The % of 1RM a set is prescribed at. */
export const STRENGTH_SET_MIN_PERCENT = 1;

export const STRENGTH_SET_MAX_PERCENT = 150;

type NewId = () => string;

/** The seconds a loaded hold was held, by the index of its step in `sessionRunSteps`, the rests included. */
export type HeldSeconds = ReadonlyMap<number, number>;

/** The reps in reserve said after the last set of a movement, by the same index. Of the app only (ADR 0075). */
export type RepsInReserve = ReadonlyMap<number, number>;

// --- The session ---

/** A session from an input already checked by `sessionInputValidate`; the parts keep the order given. */
export function sessionCreate(input: SessionInputValid, now: string, newId: NewId): Session {
  return {
    id: newId(),
    performedOn: input.performedOn,
    performedAt: input.performedAt,
    notes: input.notes,
    rpe: input.planned ? null : rating(input.rpe),
    durationSeconds: null,
    durationSource: null,
    createdAt: now,
    updatedAt: now,
    isPlanned: input.planned,
    plannedSkills: [],
    areaKey: null,
    plannedLifts: [],
    remindedBeforeAt: null,
    remindedAfterAt: null,
    plannedSets: [],
    parts: placed(input.parts, newId),
  };
}

/** Corrects the session with an input already checked. Its parts are replaced as a whole. */
export function sessionReplace(
  session: Session,
  input: SessionInputValid,
  now: string,
  held: HeldSeconds | null,
  movements: Movements,
  newId: NewId,
  reserves: RepsInReserve | null = null,
): Session {
  // A plan moved to another time is reminded again.
  const moved = input.performedOn !== session.performedOn || input.performedAt !== session.performedAt;
  const { adjustment, ...kept } = session;
  return {
    ...kept,
    ...(adjustment && !input.planned && { adjustment }),
    plannedSets:
      session.isPlanned && !input.planned ? withPlan(session, held, movements, newId, reserves) : session.plannedSets,
    remindedBeforeAt: moved ? null : session.remindedBeforeAt,
    remindedAfterAt: moved ? null : session.remindedAfterAt,
    performedOn: input.performedOn,
    performedAt: input.performedAt,
    notes: input.notes,
    isPlanned: input.planned,
    rpe: input.planned ? null : rating(input.rpe),
    durationSeconds: input.planned ? null : session.durationSeconds,
    durationSource: input.planned ? null : session.durationSource,
    parts: placed(input.parts, newId),
    updatedAt: now,
  };
}

/** A plan done as it was written: only its date, its time and its state change. */
export const sessionComplete = (
  session: Session,
  on: Day,
  at: string,
  now: string,
  held: HeldSeconds | null,
  movements: Movements,
  newId: NewId,
  reserves: RepsInReserve | null = null,
): Session => ({
  ...session,
  plannedSets: withPlan(session, held, movements, newId, reserves),
  performedOn: on,
  performedAt: at,
  isPlanned: false,
  updatedAt: now,
});

/** A plan whose parts give way to one before a run. `updatedAt` stays: a run is checked against it. */
export const sessionReplacePartsWith = (session: Session, part: SessionPart, newId: NewId): Session => ({
  ...session,
  parts: placed([part], newId),
});

const placed = (parts: readonly SessionPart[], newId: NewId): SessionPart[] =>
  parts.map((part, position) => ({ ...part, id: newId(), position }));

/** The sets as planned, one per step that is not a rest: `KeepPlan`, before the session stops being a plan. */
function withPlan(
  session: Session,
  held: HeldSeconds | null,
  movements: Movements,
  newId: NewId,
  reserves: RepsInReserve | null,
): PlannedSet[] {
  const sets = [...session.plannedSets];
  let position = 0;
  for (const [index, step] of sessionRunSteps(session, movements).entries()) {
    if (step.kind === "rest" || step.movementId === null) continue;
    const repsInReserve = reserves?.get(index);
    sets.push({
      id: newId(),
      position: position++,
      movementId: step.movementId,
      reps: step.reps,
      loadKg: step.loadKg,
      pair: step.pair,
      seconds: step.seconds,
      heldSeconds: held?.get(index) ?? null,
      isWarmup: step.part.isWarmup || step.line?.isWarmup === true || step.force?.isWarmup === true,
      ...(repsInReserve !== undefined && { repsInReserve }),
    });
  }
  return sets;
}

/** The duration of a run. Null when nothing changes: for a plan, a typed duration, or no second. */
export const sessionTimeRun = (session: Session, seconds: number, now: string): Session | null =>
  session.isPlanned || session.durationSource === "typed" || seconds <= 0
    ? null
    : { ...session, durationSeconds: seconds, durationSource: "run", updatedAt: now };

/** The duration the athlete types, which nothing overwrites. Null for a plan, or out of 1 second to a day. */
export function sessionTypeDuration(session: Session, seconds: number, now: string): Session | null {
  if (session.isPlanned || seconds <= 0 || seconds > SESSION_MAX_DURATION_SECONDS) return null;
  if (session.durationSeconds === seconds && session.durationSource === "typed") return session;
  return { ...session, durationSeconds: seconds, durationSource: "typed", updatedAt: now };
}

/** Drops the typed duration, so that the one of the linked workout counts again. Null when none was typed. */
export const sessionDropTypedDuration = (session: Session, now: string): Session | null =>
  session.durationSource === "typed"
    ? { ...session, durationSeconds: null, durationSource: null, updatedAt: now }
    : null;

/** Sets or erases the rating of a done session; a plan has none. */
export function sessionRate(session: Session, rpe: number | null, now: string): Session {
  const rated = session.isPlanned ? null : rating(rpe);
  return rated === session.rpe ? session : { ...session, rpe: rated, updatedAt: now };
}

const rating = (rpe: number | null) => (rpe !== null && rpe >= SESSION_MIN_RPE && rpe <= SESSION_MAX_RPE ? rpe : null);

/**
 * Marks the part at a position of a done session as an attempt of a version of a benchmark, or clears its mark without a
 * benchmark. Null for a plan, a position without a part, or a part that does not fit the benchmark.
 */
export function sessionMarkPart(
  session: Session,
  position: number,
  benchmark: Benchmark | null,
  version: BenchmarkLevel,
  now: string,
): Session | null {
  const part = session.isPlanned ? undefined : session.parts.find((p) => p.position === position);
  if (!part || (benchmark && !benchmarkFits(benchmark, part))) return null;
  const marked = benchmark ? sessionPartMarkAttempt(part, benchmark, version) : sessionPartUnmark(part);
  return { ...session, parts: session.parts.map((p) => (p === part ? marked : p)), updatedAt: now };
}

/** Keeps the skills a proposed Renfo was made for, and the area. */
export const sessionPlanFor = (
  session: Session,
  skills: readonly Pick<Skill, "key">[],
  areaKey: string | null = null,
): Session => ({
  ...session,
  plannedSkills: skills.map((s) => s.key),
  plannedLifts: [],
  areaKey,
});

/** Keeps the lifts a proposed Renfo was made for, and the area. */
export const sessionPlanForLifts = (
  session: Session,
  liftIds: readonly string[],
  areaKey: string | null = null,
): Session => ({ ...session, plannedLifts: [...liftIds], plannedSkills: [], areaKey });

/** The two notifications of a planned session. */
export type SessionReminder = "before" | "after";

const HOUR_MS = 3_600_000;

/** How long before and after the time of a plan its reminders are due. */
export const SESSION_REMINDER_DELAY_MS = HOUR_MS;

/** A reminder to complete a plan is not sent later than this after it was due. */
export const SESSION_REMINDER_EXPIRY_MS = 12 * HOUR_MS;

/** The reminder to send now for a plan that starts at an instant, if any. */
export function sessionReminderDue(session: Session, start: string, now: string): SessionReminder | null {
  if (!session.isPlanned) return null;
  const [starts, at] = [Date.parse(start), Date.parse(now)];
  if (session.remindedBeforeAt === null && at >= starts - SESSION_REMINDER_DELAY_MS && at < starts) return "before";
  const after = starts + SESSION_REMINDER_DELAY_MS;
  return session.remindedAfterAt === null && at >= after && at < after + SESSION_REMINDER_EXPIRY_MS ? "after" : null;
}

// --- The parts ---

const anyPart = (description: string | null, newId: NewId) => ({
  id: newId(),
  position: 0,
  description,
  sourceKind: "manual" as const,
  times: 1,
  blockRounds: null,
  isWarmup: false,
  sourceText: null,
  benchmarkKey: null,
  benchmarkVersion: null,
  movements: [],
});

export const newFreeFormPart = (description: string, newId: NewId): FreeFormPart => ({
  ...anyPart(description, newId),
  type: "free_form",
});

export const newAccessoryPart = (description: string | null, newId: NewId): AccessoryPart => ({
  ...anyPart(description, newId),
  type: "accessory",
});

export const newRestPart = (restSeconds: number, newId: NewId): RestPart => ({
  ...anyPart(null, newId),
  type: "rest",
  restSeconds,
});

/** Without `rounds` the part has no score. With `lastRoundReps` the extra reps are their sum. */
export const newAmrapPart = (
  description: string | null,
  durationSeconds: number,
  rounds: number | null,
  extraReps: number | null,
  lastRoundReps: readonly number[] | null,
  newId: NewId,
): AmrapPart => ({
  ...anyPart(description, newId),
  type: "amrap",
  durationSeconds,
  rounds,
  extraReps: rounds === null ? null : (lastRoundReps?.reduce((sum, reps) => sum + reps, 0) ?? extraReps ?? 0),
  lastRoundReps: rounds === null ? null : lastRoundReps,
});

const forTimePart = (
  description: string | null,
  timeCapSeconds: number | null,
  score: Partial<Pick<ForTimePart, "outcome" | "timeSeconds" | "repsMissing" | "repsAtCap">>,
  newId: NewId,
): ForTimePart => ({
  ...anyPart(description, newId),
  type: "for_time",
  timeCapSeconds,
  outcome: null,
  timeSeconds: null,
  repsMissing: null,
  repsAtCap: null,
  ...score,
});

export const forTimePartFinished = (
  description: string | null,
  timeCapSeconds: number | null,
  timeSeconds: number,
  newId: NewId,
) => forTimePart(description, timeCapSeconds, { outcome: "finished", timeSeconds }, newId);

export const forTimePartCapped = (
  description: string | null,
  timeCapSeconds: number,
  repsMissing: number,
  newId: NewId,
) => forTimePart(description, timeCapSeconds, { outcome: "capped", repsMissing }, newId);

/** A capped score in reps done, as from before ADR 0053. */
export const forTimePartCappedWithRepsDone = (
  description: string | null,
  timeCapSeconds: number,
  repsAtCap: number,
  newId: NewId,
) => forTimePart(description, timeCapSeconds, { outcome: "capped", repsAtCap }, newId);

/** A part of a plan, whose outcome comes once it is done. */
export const forTimePartUnscored = (description: string | null, timeCapSeconds: number | null, newId: NewId) =>
  forTimePart(description, timeCapSeconds, {}, newId);

export const newEmomPart = (
  description: string | null,
  intervalSeconds: number,
  intervalCount: number,
  totalReps: number | null,
  newId: NewId,
): EmomPart => ({ ...anyPart(description, newId), type: "emom", intervalSeconds, intervalCount, totalReps });

/** One set of a new Force part: what the C# gives in lists by the index of the set is said by the set. */
export interface NewStrengthSet {
  readonly liftId: string;
  readonly reps: number;
  readonly loadKg: Decimal | null;
  readonly warmup?: boolean;
  readonly failed?: boolean;
  /** Above the most, it is the most; below 0, none. */
  readonly repsInReserve?: number | null;
  /** Above the most, it is the most; below the least, none. */
  readonly prescribedPercent?: number | null;
}

/**
 * A Force part: its sets in order, a cap and an optional note. With `setRestSeconds`, the rest between its sets, the cap is
 * what they last (ADR 0078).
 */
export const newStrengthPart = (
  sets: readonly NewStrengthSet[],
  capSeconds: number,
  note: string | null,
  firstPrSearch: boolean,
  newId: NewId,
  setRestSeconds: number | null = null,
): StrengthPart => ({
  ...anyPart(null, newId),
  type: "strength",
  firstPrSearch,
  ...(setRestSeconds === null
    ? { capSeconds }
    : { capSeconds: strengthPartEstimatedSeconds(sets.length, setRestSeconds), setRestSeconds }),
  note,
  sets: sets.map(
    (set, position): StrengthSet => ({
      id: newId(),
      isWarmup: set.warmup === true,
      position,
      movementId: set.liftId,
      reps: set.reps,
      loadKg: set.loadKg,
      prDeclined: false,
      failed: set.failed === true,
      repsInReserve: within(set.repsInReserve, 0, FIRST_PR_SEARCH_MAX_RESERVE),
      prescribedPercent: within(set.prescribedPercent, STRENGTH_SET_MIN_PERCENT, STRENGTH_SET_MAX_PERCENT),
    }),
  ),
});

const within = (value: number | null | undefined, least: number, most: number) =>
  value == null || value < least ? null : Math.min(value, most);

/** A line to list on a part: a movement and its sets in order. */
export interface NewLine {
  readonly movementId: string;
  readonly sets: readonly NewLineSet[];
  /** As many as possible is asked of the movement, in this unit. */
  readonly maxUnit?: MaxUnit | undefined;
}

export interface NewLineSet {
  readonly reps: number | null;
  readonly quantities: readonly { readonly unit: QuantityUnit; readonly value: Decimal; readonly pair: boolean }[];
  readonly warmup: boolean;
  /** The length of this set of a rest line. */
  readonly restSeconds: number | null;
}

/**
 * Lists the lines of a part. The first `buyIn` of them are done once, before the rounds of an AMRAP; `intervals` are the
 * durations of the lines of an EMOM done in turn; `blockRounds` are the rounds of the blocks, and `blocks` the block of
 * each line, of a part made of blocks.
 */
export const sessionPartListMovements = <Part extends SessionPart>(
  part: Part,
  lines: readonly NewLine[],
  buyIn: number,
  intervals: readonly (number | null)[] | null,
  blockRounds: readonly number[] | null,
  blocks: readonly number[] | null,
  newId: NewId,
): Part => ({
  ...part,
  blockRounds,
  movements: lines.flatMap((line, position) =>
    line.sets.map(
      (set, setPosition): PartMovement => ({
        id: newId(),
        position,
        setPosition,
        movementId: line.movementId,
        isWarmup: set.warmup,
        isBuyIn: position < buyIn,
        intervalSeconds: intervals?.[position] ?? null,
        block: blockRounds ? (blocks?.[position] ?? 0) : 0,
        reps: set.reps,
        prDeclined: false,
        restSeconds: set.restSeconds,
        ...(line.maxUnit && { maxUnit: line.maxUnit }),
        quantities: set.quantities.map(
          ({ unit, value, pair }): LineQuantity => ({ id: newId(), unit, value, pair: pair && unit === "kg" }),
        ),
      }),
    ),
  ),
});

/** Records the part as an attempt of a version of a benchmark. Throws when it does not fit: `benchmarkFits`. */
export function sessionPartMarkAttempt<Part extends SessionPart>(
  part: Part,
  benchmark: Benchmark,
  version: BenchmarkLevel,
): Part {
  if (!benchmarkFits(benchmark, part)) throw new RangeError(`A part ${part.type} is no attempt of "${benchmark.key}"`);
  return { ...part, benchmarkKey: benchmark.key, benchmarkVersion: version };
}

/** Makes the part an ordinary one again. */
export const sessionPartUnmark = <Part extends SessionPart>(part: Part): Part => ({
  ...part,
  benchmarkKey: null,
  benchmarkVersion: null,
});

/** Takes the marks of the part of a plan: its source, its version of a benchmark and its warm-up flag. */
export const sessionPartKeepMarks = <Part extends SessionPart>(part: Part, plan: SessionPart): Part => ({
  ...part,
  sourceKind: plan.sourceKind,
  sourceText: plan.sourceText,
  benchmarkKey: plan.benchmarkKey,
  benchmarkVersion: plan.benchmarkVersion,
  isWarmup: part.isWarmup || plan.isWarmup,
});

/** Takes the score of a part of the same type, and keeps everything else. Throws when there is none to take. */
export function sessionPartTakeScore(part: SessionPart, scored: SessionPart): SessionPart {
  if (part.type === "amrap" && scored.type === "amrap") {
    const { rounds, extraReps, lastRoundReps } = scored;
    return { ...part, rounds, extraReps, lastRoundReps };
  }
  if (part.type === "for_time" && scored.type === "for_time") {
    const { outcome, timeSeconds, repsMissing, repsAtCap } = scored;
    return { ...part, outcome, timeSeconds, repsMissing, repsAtCap };
  }
  if (part.type === "emom" && scored.type === "emom") return { ...part, totalReps: scored.totalReps };
  throw new RangeError(`A part ${part.type} takes no score of a part ${scored.type}`);
}
