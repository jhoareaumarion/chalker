import type { Day } from "./days";
import { Decimal } from "./decimal";
import { KILOGRAMS_MAX } from "./kilograms";
import type { Movements } from "./movement";
import { renfoPlannerIsHeldInEachHand } from "./renfo-planner";
import {
  type AccessoryPart,
  type AmrapPart,
  type EmomPart,
  type ForTimePart,
  PART_MOVEMENT_MAX_PER_PART,
  PART_MOVEMENT_MAX_REPS,
  PART_MOVEMENT_MAX_SETS,
  type PartLine,
  type PartMovement,
  partMovementOrderedQuantities,
  SESSION_PART_MAX_BLOCK_ROUNDS,
  SESSION_PART_MAX_TIMES,
  type Session,
  type SessionPart,
  STRENGTH_PART_MAX_SETS,
  STRENGTH_SET_MAX_REPS,
  type StrengthPart,
  sessionPartBlocks,
  sessionPartHasScore,
  sessionPartLines,
} from "./session";
import { SESSION_INPUT_MAX_PARTS } from "./session-input";
import {
  forTimePartUnscored,
  type NewLine,
  type NewLineSet,
  newAccessoryPart,
  newAmrapPart,
  newEmomPart,
  newFreeFormPart,
  newRestPart,
  newStrengthPart,
  sessionComplete,
  sessionPartKeepMarks,
  sessionPartListMovements,
  sessionPartTakeScore,
  sessionReplace,
} from "./session-rules";
import { type RunStep, sessionRunIsWod } from "./session-run";
import { SESSION_RUN_MAX_EXTRAS, sessionRunIsMaxSet, sessionRunRounds } from "./session-run-rules";
import { sessionRunIsRest, sessionRunSteps } from "./session-run-steps";

// SessionRun.cs: the end of a run (ADR 0032), a plan turned into a done session.

/** The movement of a ladder a set was done with instead of the planned one: the set keeps its reps and has no load. */
export interface RunVariant {
  readonly movementId: string;
  /** The default box height of the athlete, for a movement done on a box. */
  readonly boxCm: Decimal | null;
}

/** What was done at a step. */
export interface RunResult {
  readonly reps: number | null;
  readonly loadKg: Decimal | null;
  /** The seconds a loaded hold was held. */
  readonly seconds: number | null;
  /** A Force set that failed. */
  readonly failed: boolean;
  /** The reps left after a set of the search of a first max, or after the last one of a movement of a proposed Renfo. */
  readonly repsInReserve: number | null;
  readonly variant: RunVariant | null;
}

export const newRunResult = (
  reps: number | null,
  loadKg: Decimal | null,
  more: Partial<RunResult> = {},
): RunResult => ({ reps, loadKg, seconds: null, failed: false, repsInReserve: null, variant: null, ...more });

/** A Force set the run added, after a failed attempt or in a search: `after` is the index of the step it follows. */
export interface RunExtra {
  readonly after: number;
  readonly result: RunResult;
}

/** When a run started, on the clock of the athlete. */
export interface RunStart {
  readonly on: Day;
  /** "18:05:00": the time of a session has no seconds. */
  readonly at: string;
}

interface Done {
  readonly step: RunStep;
  readonly result: RunResult;
}

type Scores = ReadonlyMap<number, SessionPart>;

type NewId = () => string;

const NO_LOAD = Decimal.of(0);

/**
 * The done session of a plan. `results` are by the index of a step in `sessionRunSteps`; a step without one was not done.
 * A plan done as written keeps its structure. Otherwise a superset keeps its rounds as they were done, and each line of
 * any other part holds its done sets, the part being done once. A WOD done keeps what was planned and takes its score
 * from `scores`, by its position: a part of its type, as `sessionInputScore` gives it. Null when nothing was done, when a
 * WOD done has no score, or when it makes too many parts.
 */
export function sessionRunFinish(
  session: Session,
  results: ReadonlyMap<number, RunResult>,
  started: RunStart,
  now: string,
  extras: readonly RunExtra[],
  scores: Scores,
  movements: Movements,
  newId: NewId,
): Session | null {
  const steps = sessionRunSteps(session, movements);
  const wods = steps.filter((step, i) => step.kind === "wod" && results.has(i)).map((step) => step.part);
  const isScored = (part: SessionPart) => {
    const score = scores.get(part.position);
    return score !== undefined && score.type === part.type && sessionPartHasScore(score);
  };
  if (!wods.every(isScored)) return null;

  const held = new Map([...results].flatMap(([i, { seconds }]) => (seconds === null ? [] : [[i, seconds] as const])));
  // Those of a Force set stay with the set done; a line of a Renfo has no place for them (ADR 0075).
  const reserves = new Map(
    [...results].flatMap(([i, { repsInReserve }]) =>
      repsInReserve === null || steps[i]?.part.type !== "accessory" ? [] : [[i, repsInReserve] as const],
    ),
  );
  // Only a work set of a Force part can be followed by another attempt.
  const added = extras
    .filter(({ after }) => steps[after]?.kind === "set" && steps[after].force?.isWarmup === false)
    .slice(0, SESSION_RUN_MAX_EXTRAS);
  if (added.length === 0 && steps.every((step, i) => step.kind === "rest" || isAsPlanned(step, results.get(i)))) {
    const parts = session.parts.map((part) => (wods.includes(part) ? withScore(part, part, scores) : part));
    return sessionComplete({ ...session, parts }, started.on, started.at, now, held, movements, newId, reserves);
  }

  const done = steps.flatMap((step, i): Done[] => {
    if (step.kind === "rest") return [];
    const own = results.get(i);
    // An added set comes right after the step it follows, in the order it was done.
    return [...(own ? [own] : []), ...added.filter((extra) => extra.after === i).map((extra) => extra.result)]
      .filter(({ reps }) => (step.reps === null && !sessionRunIsMaxSet(step)) || reps === null || reps > 0) // A set of no rep was not done.
      .map((result) => ({ step, result }));
  });
  const kept = session.parts
    .toSorted((a, b) => a.position - b.position)
    .flatMap((part) =>
      part.type === "rest"
        ? [newRestPart(part.restSeconds, newId)]
        : doneParts(
            part,
            done.filter((d) => d.step.part === part),
            scores,
            movements,
            newId,
          ),
    );
  // A rest stands between two parts kept, as a rest line does between two lines.
  const isWork = (part: SessionPart | undefined) => part !== undefined && part.type !== "rest";
  const parts = kept.filter((part, i) => isWork(part) || (isWork(kept[i - 1]) && kept.slice(i + 1).some(isWork)));
  if (parts.length === 0 || parts.length > SESSION_INPUT_MAX_PARTS) return null;

  const { on: performedOn, at: performedAt } = started;
  const input = { performedOn, performedAt, notes: session.notes, parts, planned: false, rpe: null };
  return sessionReplace(session, input, now, held, movements, newId, reserves);
}

const isAsPlanned = (step: RunStep, result: RunResult | undefined) =>
  result !== undefined &&
  result.reps === step.reps &&
  sameLoad(result.loadKg, step.loadKg) &&
  !result.failed &&
  (result.repsInReserve === null || step.part.type === "accessory") &&
  result.variant === null;

const sameLoad = (a: Decimal | null, b: Decimal | null) => (a && b ? a.equals(b) : a === b);

/** The part with the score of the one of the plan. */
function withScore(part: SessionPart, plan: SessionPart, scores: Scores): SessionPart {
  const score = scores.get(plan.position);
  return score ? sessionPartTakeScore(part, score) : part;
}

/** What is left of a part: nothing, itself, or several parts for a Force part of more sets than one holds. */
function doneParts(
  part: SessionPart,
  done: readonly Done[],
  scores: Scores,
  movements: Movements,
  newId: NewId,
): readonly SessionPart[] {
  if (done.length === 0) return [];
  // A WOD stays as it was planned, with its score.
  if (sessionRunIsWod(part)) return [withScore(unscored(part, newId), part, scores)];
  if (part.type === "strength") {
    return chunks(done, STRENGTH_PART_MAX_SETS).map((sets) => marked(forceOf(part, sets, newId), part));
  }
  if (part.type !== "accessory") return [newFreeFormPart(part.description ?? "", newId)];

  const superset = isSuperset(part, movements) ? supersetOf(part, done, movements, newId) : null;
  if (superset) return [superset];

  const { lines, endsWithRest } = doneLines(sessionPartLines(part), done, movements);
  const own = endsWithRest ? lines.slice(0, -1) : lines;
  // Rounds done become sets: a rest said once for each round is said for each set.
  const most = Math.max(0, ...own.filter((line) => line.sets[0]?.restSeconds === null).map((line) => line.sets.length));
  const told = own.map((line) => {
    const [first, ...others] = line.sets;
    return first && first.restSeconds !== null && others.length === 0 && most > 1
      ? { ...line, sets: Array.from({ length: most }, () => first) }
      : line;
  });
  const renfo = newAccessoryPart(part.description, newId);
  const listed = told.slice(0, PART_MOVEMENT_MAX_PER_PART);
  return [marked(sessionPartListMovements(renfo, listed, 0, null, null, null, newId), part)];
}

const forceOf = (part: StrengthPart, sets: readonly Done[], newId: NewId): StrengthPart =>
  newStrengthPart(
    sets.map(({ step, result }) => ({
      liftId: step.movementId ?? "",
      reps: clamp(result.reps ?? step.reps ?? 0, 1, STRENGTH_SET_MAX_REPS),
      // One that was not noted in the plan and not given in the run still is not.
      loadKg: result.loadKg || step.loadKg ? clampLoad(result.loadKg ?? NO_LOAD) : null,
      warmup: step.force?.isWarmup === true,
      failed: result.failed,
      repsInReserve: result.repsInReserve,
      // The % of 1RM prescribed stays with its set; the load is the one lifted.
      prescribedPercent: step.force?.prescribedPercent ?? null,
    })),
    part.capSeconds ?? 0,
    part.note,
    part.firstPrSearch,
    newId,
    part.setRestSeconds ?? null,
  );

/** A Renfo done round by round: several rounds, at least one of them of several movements. */
const isSuperset = (part: AccessoryPart, movements: Movements) =>
  sessionRunRounds(part) > 1 &&
  sessionPartBlocks(part).some((block) => block.lines.filter((line) => !sessionRunIsRest(line, movements)).length > 1);

/**
 * A superset as it was done: its rounds in order, those alike that follow one another in one block. Null when it takes
 * more lines than a part has: it is then told by sets, so that nothing done is left out.
 */
function supersetOf(
  plan: AccessoryPart,
  done: readonly Done[],
  movements: Movements,
  newId: NewId,
): AccessoryPart | null {
  const blocks: { rounds: number; lines: readonly NewLine[] }[] = [];
  let round = 0;
  let closing = false;
  for (const block of sessionPartBlocks(plan)) {
    for (let inBlock = 0; inBlock < block.rounds; inBlock++) {
      round++;
      const { lines, endsWithRest } = doneLines(
        block.lines,
        done.filter((d) => d.step.round === round),
        movements,
      );
      if (lines.length === 0) continue;
      closing = endsWithRest;
      const last = blocks.at(-1);
      if (last && last.rounds < SESSION_PART_MAX_BLOCK_ROUNDS && alike(last.lines, lines)) last.rounds++;
      else blocks.push({ rounds: 1, lines });
    }
  }

  // Nothing follows the last round: the rest that closes it was not taken.
  const last = blocks.at(-1);
  if (closing && last?.rounds === 1) last.lines = last.lines.slice(0, -1);

  const lines = blocks.flatMap((block) => block.lines);
  if (lines.length > PART_MOVEMENT_MAX_PER_PART) return null;

  const renfo = newAccessoryPart(plan.description, newId);
  // One block is a Renfo with its number of times, as the form saves it.
  const [only, ...others] = blocks;
  if (only && others.length === 0 && only.rounds <= SESSION_PART_MAX_TIMES) {
    const listed = marked(sessionPartListMovements(renfo, lines, 0, null, null, null, newId), plan);
    return { ...listed, times: only.rounds };
  }
  const rounds = blocks.map((block) => block.rounds);
  const blockOf = blocks.flatMap((block, b) => block.lines.map(() => b));
  return marked(sessionPartListMovements(renfo, lines, 0, null, rounds, blockOf, newId), plan);
}

const alike = (one: readonly NewLine[], other: readonly NewLine[]) =>
  sameItems(
    one,
    other,
    (a, b) =>
      a.movementId === b.movementId &&
      a.maxUnit === b.maxUnit &&
      sameItems(
        a.sets,
        b.sets,
        (x, y) =>
          x.reps === y.reps &&
          x.warmup === y.warmup &&
          x.restSeconds === y.restSeconds &&
          sameItems(
            x.quantities,
            y.quantities,
            (p, q) => p.unit === q.unit && p.value.equals(q.value) && p.pair === q.pair,
          ),
      ),
  );

const sameItems = <T>(a: readonly T[], b: readonly T[], same: (a: T, b: T) => boolean) =>
  a.length === b.length &&
  a.every((item, i) => {
    const other = b[i];
    return other !== undefined && same(item, other);
  });

/** The lines with what was done of each, those with nothing done left out. */
function doneLines(
  planned: readonly PartLine[],
  done: readonly Done[],
  movements: Movements,
): { readonly lines: readonly NewLine[]; readonly endsWithRest: boolean } {
  const lines: NewLine[] = [];
  let endsWithRest = false;
  for (const line of planned) {
    const [{ movementId, maxUnit }] = line;
    if (sessionRunIsRest(line, movements)) {
      // A rest stands between two lines kept.
      if (lines.length > 0 && !endsWithRest) {
        const sets = line.map(({ restSeconds }) => ({ reps: null, quantities: [], warmup: false, restSeconds }));
        lines.push({ movementId, sets });
        endsWithRest = true;
      }
      continue;
    }

    // A variant is a line of its own, between those of the planned movement.
    const runs: { movementId: string; sets: NewLineSet[] }[] = [];
    for (const { step, result } of done) {
      if (!step.line || !line.includes(step.line)) continue;
      const id = result.variant?.movementId ?? movementId;
      const set = setOf(step.line, result, movements);
      const last = runs.at(-1);
      if (last?.movementId === id) last.sets.push(set);
      else runs.push({ movementId: id, sets: [set] });
    }
    for (const run of runs) {
      for (const sets of chunks(run.sets, PART_MOVEMENT_MAX_SETS)) {
        lines.push({ movementId: run.movementId, sets, maxUnit });
      }
    }
    if (runs.length > 0) endsWithRest = false;
  }
  return { lines, endsWithRest };
}

/** The reps of a set as done; those of a set in max were not planned. */
function repsOf({ reps: planned, maxUnit }: PartMovement, done: number | null): number | null {
  const reps = planned === null && maxUnit !== "reps" ? null : (done ?? planned);
  return reps === null ? null : clamp(reps, 1, PART_MOVEMENT_MAX_REPS);
}

/** A set as done: the planned one with the reps and the load of the result. */
function setOf(planned: PartMovement, { reps, loadKg, variant }: RunResult, movements: Movements): NewLineSet {
  const done = {
    reps: repsOf(planned, reps),
    warmup: planned.isWarmup,
    restSeconds: null,
  };
  if (variant) {
    return { ...done, quantities: variant.boxCm ? [{ unit: "cm", value: variant.boxCm, pair: false }] : [] };
  }

  const others = partMovementOrderedQuantities(planned)
    .filter((q) => q.unit !== "kg")
    .map(({ unit, value, pair }) => ({ unit, value, pair }));
  if (!loadKg?.greaterThan(0)) return { ...done, quantities: others };
  const pair =
    planned.quantities.find((q) => q.unit === "kg")?.pair ??
    renfoPlannerIsHeldInEachHand(movements.get(planned.movementId)?.name ?? null);
  return { ...done, quantities: [{ unit: "kg", value: clampLoad(loadKg), pair }, ...others] };
}

/** A new part holding a planned WOD as it was: its type, its prescription, its lines and its marks. */
function unscored(plan: AmrapPart | ForTimePart | EmomPart, newId: NewId): SessionPart {
  const lines = sessionPartLines(plan);
  const listed = sessionPartListMovements(
    emptyWod(plan, newId),
    lines.map((line) => ({
      movementId: line[0].movementId,
      maxUnit: line[0].maxUnit,
      sets: line.map((set) => ({
        reps: set.reps,
        quantities: partMovementOrderedQuantities(set),
        warmup: set.isWarmup,
        restSeconds: set.restSeconds,
      })),
    })),
    lines.filter(([first]) => first.isBuyIn).length,
    lines.map(([first]) => first.intervalSeconds),
    plan.blockRounds,
    lines.map(([first]) => first.block),
    newId,
  );
  return sessionPartKeepMarks({ ...listed, times: plan.times }, plan);
}

function emptyWod(plan: AmrapPart | ForTimePart | EmomPart, newId: NewId): SessionPart {
  switch (plan.type) {
    case "amrap":
      return newAmrapPart(plan.description, plan.durationSeconds, null, null, null, newId);
    case "for_time":
      return forTimePartUnscored(plan.description, plan.timeCapSeconds, newId);
    case "emom":
      return newEmomPart(plan.description, plan.intervalSeconds, plan.intervalCount, null, newId);
  }
}

/** Done once, as its lines hold every set, unless it is a Renfo in words; and a warm-up when it was planned as one. */
const marked = <Part extends SessionPart>(done: Part, plan: SessionPart): Part => ({
  ...done,
  times: plan.type === "accessory" && plan.movements.length === 0 ? plan.times : 1,
  isWarmup: plan.isWarmup,
});

const clamp = (value: number, least: number, most: number) => Math.min(Math.max(value, least), most);

const clampLoad = (load: Decimal) =>
  load.lessThan(0) ? NO_LOAD : load.greaterThan(KILOGRAMS_MAX) ? KILOGRAMS_MAX : load;

const chunks = <T>(items: readonly T[], size: number): readonly (readonly T[])[] =>
  Array.from({ length: Math.ceil(items.length / size) }, (_, i) => items.slice(i * size, (i + 1) * size));
