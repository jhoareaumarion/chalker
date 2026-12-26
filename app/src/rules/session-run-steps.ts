import { type Movements, movementIsSeeded } from "./movement";
import {
  RENFO_PLANNER_HOLD_SECONDS,
  RENFO_PLANNER_MAX_HOLD_SECONDS,
  RENFO_PLANNER_SET_SECONDS,
  RENFO_PLANNER_SETUP_SECONDS,
  RENFO_PLANNER_WARMUP_SECONDS,
  renfoPlannerIsHeldInEachHand,
  renfoPlannerIsLoadedHold,
} from "./renfo-planner";
import {
  type AmrapPart,
  type EmomPart,
  emomPartTotalSeconds,
  type ForTimePart,
  type PartLine,
  type PartMovement,
  partMovementOrderedQuantities,
  type RestPart,
  type Session,
  type SessionPart,
  type StrengthPart,
  sessionPartBlocks,
} from "./session";
import { type RunStep, sessionRunIsWod } from "./session-run";

// SessionRun.cs: a session as the steps to do (ADR 0032). The end of a run is in session-run-finish.ts.

/** The steps in the order they are done. A result of a run is kept by the index of its step in this list. */
export const sessionRunSteps = (session: Session, movements: Movements): readonly RunStep[] =>
  session.parts.toSorted((a, b) => a.position - b.position).flatMap((part) => stepsOf(part, movements));

/**
 * The steps as the run shows them: with a rest after every part but the last, the one planned there or else
 * `restSeconds`, and with those of `forceRests` between the sets of a Force part. These rests are on the screen only: a
 * step is reported by its index in `sessionRunSteps`.
 */
export function sessionRunPaced(
  session: Session,
  movements: Movements,
  restSeconds = RENFO_PLANNER_SETUP_SECONDS,
  forceRests?: (part: StrengthPart) => readonly number[] | null,
): readonly RunStep[] {
  // By the part itself, not by its id or position: the C# compares the objects.
  const byPart = new Map<SessionPart, RunStep[]>();
  for (const step of sessionRunSteps(session, movements)) {
    const steps = byPart.get(step.part);
    if (steps) steps.push(step);
    else byPart.set(step.part, [step]);
  }
  const parts = [...byPart];
  return parts.flatMap(([part, steps], i) => {
    const rests = part.type === "strength" ? (forceRests?.(part) ?? null) : null;
    const paced = part.type === "strength" && rests ? rested(part, steps, rests) : steps;
    const next = parts[i + 1];
    if (!next) return paced;
    const seconds = plannedRest(session, part, next[0]) ?? restSeconds;
    return [...paced, newStep(part, "rest", part.times, seconds, { seconds, betweenParts: true })];
  });
}

/**
 * The line is a rest. One without a time is told by its movement of the seed, as nothing else is stored. Private in the
 * C#, exported for the end of a run.
 */
export function sessionRunIsRest([first]: PartLine, movements: Movements): boolean {
  if (first.restSeconds !== null) return true;
  const movement = movements.get(first.movementId);
  return movement !== undefined && movementIsSeeded(movement) && movement.name === "Rest";
}

/** A step with the default values of the record of C#. */
const newStep = (
  part: SessionPart,
  kind: RunStep["kind"],
  round: number,
  cost: number,
  more: Partial<RunStep> = {},
): RunStep => ({
  part,
  kind,
  round,
  cost,
  movementId: null,
  movement: null,
  reps: null,
  loadKg: null,
  loadable: false,
  seconds: null,
  others: null,
  line: null,
  force: null,
  pair: false,
  betweenParts: false,
  maxSeconds: null,
  betweenSets: false,
  ...more,
});

/** The rest planned between two parts that follow one another in a run, null without one; two in a row are one. */
function plannedRest(session: Session, before: SessionPart, after: SessionPart): number | null {
  const rests = session.parts.filter(
    (p): p is RestPart => p.type === "rest" && p.position > before.position && p.position < after.position,
  );
  return rests.length === 0 ? null : sum(rests.map((r) => r.restSeconds));
}

// The cap of the part holds its rests too: the sets share what the rests leave, each of them at least a set's time.
function rested(part: StrengthPart, sets: readonly RunStep[], rests: readonly number[]): readonly RunStep[] {
  const cost =
    part.capSeconds === null
      ? RENFO_PLANNER_SET_SECONDS
      : Math.max(RENFO_PLANNER_SET_SECONDS, Math.trunc((part.capSeconds - sum(rests)) / sets.length));
  return sets.flatMap((set, i) => {
    const seconds = rests[i];
    return seconds === undefined
      ? [{ ...set, cost }]
      : [{ ...set, cost }, newStep(part, "rest", set.round, seconds, { seconds, betweenSets: true })];
  });
}

function stepsOf(part: SessionPart, movements: Movements): readonly RunStep[] {
  // A rest between two parts is on the screen only (sessionRunPaced): it is not something to say done.
  if (part.type === "rest") return [];

  // A WOD is done in one go with the clock of the box, planned for its duration, cap or intervals.
  if (sessionRunIsWod(part)) return [newStep(part, "wod", 1, wodSeconds(part) * part.times)];

  if (part.type === "strength") return strengthSteps(part, movements);

  if (part.movements.length === 0) return [newStep(part, "free", 1, 0)];

  // The rounds of every block follow one another and are counted on through the blocks: "3 rounds of A, then 2 of B" runs
  // as rounds 1 to 5 of 5.
  const steps: RunStep[] = [];
  let round = 0;
  for (const { rounds, lines } of sessionPartBlocks(part)) {
    for (let inBlock = 0; inBlock < rounds; inBlock++) {
      round++;
      steps.push(...roundSteps(part, round, lines, rounds === 1, movements));
    }
  }

  // Nothing follows the last round: its closing rests are not ones.
  while (steps.length > 1 && steps.at(-1)?.kind === "rest") steps.pop();

  return part.isWarmup ? sharingTheWarmup(steps) : steps;
}

function wodSeconds(part: AmrapPart | ForTimePart | EmomPart): number {
  switch (part.type) {
    case "amrap":
      return part.durationSeconds;
    case "for_time":
      return part.timeCapSeconds ?? 0;
    case "emom":
      return emomPartTotalSeconds(part);
  }
}

// A Force part stores a cap and no rest: its sets share the cap.
function strengthSteps(part: StrengthPart, movements: Movements): readonly RunStep[] {
  const sets = part.sets.toSorted((a, b) => a.position - b.position);
  const cost = part.capSeconds === null ? RENFO_PLANNER_SET_SECONDS : Math.trunc(part.capSeconds / sets.length);
  return Array.from({ length: part.times }, (_, i) =>
    sets.map((force) =>
      newStep(part, "set", i + 1, cost, {
        movementId: force.movementId,
        movement: movements.get(force.movementId)?.name ?? null,
        reps: force.reps,
        loadKg: force.loadKg,
        loadable: true,
        force,
      }),
    ),
  ).flat();
}

/** One round of a block. `once`: the block is done once, so its lines may be told by sets. */
function roundSteps(
  part: SessionPart,
  round: number,
  lines: readonly PartLine[],
  once: boolean,
  movements: Movements,
): readonly RunStep[] {
  const steps: RunStep[] = [];
  // The rest line that the current line takes after each of its sets.
  let closing: PartLine | null = null;
  for (const [l, line] of lines.entries()) {
    if (line === closing) {
      closing = null;
    } else if (sessionRunIsRest(line, movements)) {
      // A rest line runs like any line: each of its sets in turn, each round.
      steps.push(...line.map((set) => restStep(part, round, set)));
    } else {
      // By sets, a rest is taken after each set: "4 × 12, rest 4 × 1:30" is a set, then a rest, four times.
      if (once) closing ??= restsAfter(lines, l, movements);
      for (const [s, set] of line.entries()) {
        steps.push(setStep(part, round, set, movements));
        const rest = closing?.[s];
        if (rest) steps.push(restStep(part, round, rest));
      }
    }
  }
  return steps;
}

/**
 * The rest line taken after each set of the movements from `first` to it; null when there is none, or when it is one that
 * runs in its turn. It has as many rests as the movement with the most sets, of those above it or of the block: the ones
 * a movement with fewer sets leaves are not taken.
 */
function restsAfter(lines: readonly PartLine[], first: number, movements: Movements): PartLine | null {
  const index = lines.findIndex((line, i) => i >= first && sessionRunIsRest(line, movements));
  const rests = lines[index];
  if (!rests || rests.length === 1) return null;
  const most = (of: readonly PartLine[]) => Math.max(...of.map((line) => line.length));
  return rests.length === most(lines.slice(first, index)) ||
    rests.length === most(lines.filter((line) => !sessionRunIsRest(line, movements)))
    ? rests
    : null;
}

/** The warm-up is planned as its ten minutes: what its timed steps leave is shared by its other sets. */
function sharingTheWarmup(steps: readonly RunStep[]): readonly RunStep[] {
  const open = steps.filter((s) => s.kind === "set").length;
  const timed = sum(steps.filter((s) => s.kind !== "set").map((s) => s.cost));
  const cost = Math.trunc(Math.max(0, RENFO_PLANNER_WARMUP_SECONDS - timed) / open);
  return steps.map((s) => (s.kind === "set" ? { ...s, cost } : s));
}

const restStep = (part: SessionPart, round: number, { restSeconds }: PartMovement): RunStep =>
  newStep(part, "rest", round, restSeconds ?? 0, { seconds: restSeconds });

function setStep(part: SessionPart, round: number, set: PartMovement, movements: Movements): RunStep {
  const movement = movements.get(set.movementId);
  const name = movement?.name ?? null;
  const quantities = partMovementOrderedQuantities(set);
  const time = quantities.find((q) => q.unit === "second" || q.unit === "minute");
  // A carry or a loaded hold of a Renfo has its load on its line, which takes one quantity: it is timed all the same,
  // planned for 30 s and held for up to 45.
  const loadedHold =
    !time &&
    set.reps === null &&
    set.maxUnit === undefined &&
    renfoPlannerIsLoadedHold(name) &&
    part.type === "accessory" &&
    quantities.every((q) => q.unit === "kg");
  const seconds = time
    ? time.value.times(time.unit === "minute" ? 60 : 1).toInteger()
    : loadedHold
      ? RENFO_PLANNER_HOLD_SECONDS
      : null;
  const load = quantities.find((q) => q.unit === "kg");
  return newStep(part, seconds === null ? "set" : "timed", round, seconds ?? RENFO_PLANNER_SET_SECONDS, {
    movementId: set.movementId,
    movement: name,
    reps: set.reps,
    loadKg: load?.value ?? null,
    // A hold planned without its load is given one in the run.
    loadable: load !== undefined || loadedHold || movement?.isLift === true,
    seconds,
    others: quantities
      .filter((q) => q.unit !== "kg" && q.unit !== "second" && q.unit !== "minute")
      .map(({ unit, value }) => ({ unit, value })),
    line: set,
    pair: load?.pair ?? (loadedHold && renfoPlannerIsHeldInEachHand(name)),
    maxSeconds: loadedHold ? RENFO_PLANNER_MAX_HOLD_SECONDS : null,
  });
}

const sum = (numbers: readonly number[]) => numbers.reduce((total, n) => total + n, 0);
