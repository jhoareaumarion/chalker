import { ATHLETE_BARS } from "./athlete";
import { barbellPlatesFewest } from "./barbell-plates";
import type { Day } from "./days";
import { Decimal } from "./decimal";
import { DURATION_LEAST, DURATION_MOST } from "./duration";
import {
  FIRST_PR_SEARCH_MAX_RESERVE,
  FIRST_PR_SEARCH_REPS,
  firstPrSearchAdd,
  firstPrSearchLowerBody,
  firstPrSearchRestSeconds,
} from "./first-pr-search";
import { forceRestsChosen, forceRestsOf } from "./force-rests";
import { type Rise, risesHeld } from "./heavy-day";
import { localTime } from "./local-time";
import { type Movements, movementKeyOf } from "./movement";
import { type MovementCatalogue, movementCatalogueFind, type SeedMovement } from "./movement-catalogue";
import { MOVEMENT_CATALOGUE_IMPLEMENT_NAMES, movementCatalogueLadderOf } from "./movement-catalogue-rules";
import type { NightSuggestion } from "./night-bands";
import { partTextType } from "./part-text";
import { type QuantityUnit, quantityCode } from "./quantity";
import { RENFO_PLANNER_MAX_HOLD_SECONDS } from "./renfo-planner";
import type { RunWords } from "./run-words";
import type {
  AmrapPart,
  EmomPart,
  ForTimeOutcome,
  ForTimePart,
  PartMovement,
  Session,
  SessionPart,
  StrengthPart,
} from "./session";
import {
  type AdjustedValue,
  runStandardOf,
  SESSION_ADJUSTMENT_RECOVERY_MINUTES,
  sessionAdjustmentLighten,
  sessionAdjustmentRecover,
} from "./session-adjustment";
import { type Equipment, sessionEquipmentOf, sessionEquipmentUsesBar } from "./session-equipment";
import { newLineFields, newPartFields, type PartFields } from "./session-fields";
import {
  type FormError,
  type SessionError,
  sessionInputLineUnit,
  sessionInputPlannedFields,
  sessionInputRoundCounts,
  sessionInputScore,
  sessionInputSumOfSets,
} from "./session-input";
import { SESSION_MAX_DURATION_SECONDS, sessionRate, sessionTimeRun, sessionTypeDuration } from "./session-rules";
import { type RunStep, sessionRunIsWod } from "./session-run";
import { newRunResult, type RunResult, type RunVariant, sessionRunFinish } from "./session-run-finish";
import { sessionRunCanScale } from "./session-run-rules";
import { sessionRunPaced, sessionRunSteps } from "./session-run-steps";

// Pages/Sessions/Run.cshtml.cs: a planned session made ready for its run, and what the run did saved. Its texts are in
// run-text.ts, and what happens between the two in run-progress.ts.

type NewId = () => string;

export type WodPart = AmrapPart | ForTimePart | EmomPart;

/** A part with its steps and the letter it goes by; null for a warm-up. */
export interface RunBlock {
  readonly part: SessionPart;
  readonly letter: string | null;
  readonly steps: readonly RunStep[];
  readonly equipment: readonly Equipment[];
}

/** A tile of the last round of an AMRAP: the movement of the line and what it counts in one round. */
export interface RunTile {
  readonly name: string;
  readonly count: number;
  readonly unit: QuantityUnit | null;
}

/** What the score of a WOD asks. */
export interface RunWod {
  readonly part: WodPart;
  /** Its place among the blocks. */
  readonly index: number;
  readonly tiles: readonly RunTile[];
  /** What the result of an EMOM starts with, the sum of its sets; 0 for a benchmark. */
  readonly sum: number;
  /** The rounds its lines make from their sets; null when they are typed. */
  readonly setRounds: number | null;
}

/** The bars a run can be done with, the lightest first. */
export const RUN_BARS: readonly number[] = ATHLETE_BARS.toSorted((a, b) => a - b);

/** The answers to « Combien de reps aurais-tu encore pu faire ? », the last one meaning that many or more. */
export const RUN_RESERVES: readonly number[] = Array.from({ length: FIRST_PR_SEARCH_MAX_RESERVE + 1 }, (_, n) => n);

/** The rest after a set of the search of a first max, by the reps in reserve. */
export const RUN_SEARCH_RESTS: readonly number[] = RUN_RESERVES.map(firstPrSearchRestSeconds);

/** The parts with the rests a run adds: `restSeconds` between two of them, and those of the Force parts of the app. */
export function runBlocks(
  session: Session,
  movements: Movements,
  restSeconds: number,
  catalogue: MovementCatalogue,
): readonly RunBlock[] {
  const rests = (part: StrengthPart) => {
    const chosen = forceRestsChosen(part);
    if (chosen) return chosen;
    const lift = movements.get(part.sets[0]?.movementId ?? "");
    const seed = lift && movementCatalogueFind(catalogue, lift.nameKey);
    return lift && seed ? forceRestsOf(part, seed, session.plannedLifts.includes(lift.id)) : null;
  };
  const steps = sessionRunPaced(session, movements, restSeconds, rests);
  return [...lettered(steps)].map(([part, letter]) => ({
    part,
    letter,
    steps: steps.filter((step) => step.part === part),
    equipment: sessionEquipmentOf(part, movements, catalogue, MOVEMENT_CATALOGUE_IMPLEMENT_NAMES),
  }));
}

/** The letter of each part of these steps but the warm-ups. */
function lettered(steps: readonly RunStep[]): ReadonlyMap<SessionPart, string | null> {
  let letters = 0;
  const parts = new Set(steps.map((step) => step.part));
  return new Map([...parts].map((part) => [part, part.isWarmup ? null : String.fromCharCode(65 + letters++)]));
}

/** The rests between the sets of Force parts, which the progress kept of a run counts as steps. */
export const runSetRests = (blocks: readonly RunBlock[]) =>
  blocks.flatMap((block) => block.steps).filter((step) => step.betweenSets).length;

/**
 * For a work set of 3 of the search of a first max, the kg to add after it by the reps in reserve, 0 where the search
 * stops; null for any other step.
 */
export function runSearchAdds(
  { part, force }: RunStep,
  movements: Movements,
  catalogue: MovementCatalogue,
): readonly Decimal[] | null {
  if (part.type !== "strength" || !part.firstPrSearch) return null;
  if (!force || force.isWarmup || force.reps !== FIRST_PR_SEARCH_REPS) return null;
  const seed = movementCatalogueFind(catalogue, movements.get(force.movementId)?.nameKey ?? "");
  if (!seed) return null;
  const lower = firstPrSearchLowerBody(seed);
  return RUN_RESERVES.map((reserve) => firstPrSearchAdd(lower, reserve));
}

/** The ladder of scaling of a set, the easiest first, when it can be scaled. */
export const runLadder = (step: RunStep, catalogue: MovementCatalogue): readonly SeedMovement[] | null =>
  sessionRunCanScale(step) ? movementCatalogueLadderOf(catalogue, movementKeyOf(step.movement)) : null;

/** The loads these steps put on a barbell, each once, the lightest first. */
export function runBarbellLoads(
  steps: readonly RunStep[],
  movements: Movements,
  catalogue: MovementCatalogue,
): readonly Decimal[] {
  const loads = steps
    .filter((step) => sessionEquipmentUsesBar(step, movements, catalogue))
    .flatMap(({ loadKg }) => (loadKg?.greaterThan(0) ? [loadKg] : []))
    .toSorted((a, b) => a.compare(b));
  return loads.filter((load, i) => !loads[i - 1]?.equals(load));
}

/** The plates to take out for the whole session with this bar, those of one side: the fewest that make every load. */
export const runPlates = (
  blocks: readonly RunBlock[],
  barKg: number,
  movements: Movements,
  catalogue: MovementCatalogue,
): readonly Decimal[] => {
  const steps = blocks.flatMap((block) => block.steps);
  return barbellPlatesFewest(runBarbellLoads(steps, movements, catalogue), Decimal.of(barKg));
};

/** The WODs, whose score the end of the run asks. */
export const runWods = (blocks: readonly RunBlock[], movements: Movements): readonly RunWod[] =>
  blocks.flatMap(({ part }, index) => {
    if (!sessionRunIsWod(part)) return [];
    const sum = part.benchmarkKey === null ? sessionInputSumOfSets(sessionInputPlannedFields(part)) : 0;
    return [{ part, index, ...tilesOf(part, movements), sum }];
  });

function tilesOf(part: WodPart, movements: Movements): Pick<RunWod, "tiles" | "setRounds"> {
  const lines = sessionInputPlannedFields(part).movements ?? [];
  const { rounds, counts } = sessionInputRoundCounts(lines);
  const tiles = lines.map((line, i) => ({
    name: movements.get(line.movementId)?.name ?? "",
    count: counts[i] ?? 0,
    unit: sessionInputLineUnit(line),
  }));
  return { tiles, setRounds: rounds };
}

/** "15", or "15 cal": what a tile counts in one round. */
export const runCountOf = ({ count, unit }: RunTile) =>
  unit === null ? String(count) : `${count} ${quantityCode(unit)}`;

// --- An adjustment of the plan before its run ---

/** The adjustment a run follows. */
export type RunAdjustment = Exclude<NightSuggestion, "none">;

const CODES: Readonly<Record<RunAdjustment, string>> = { lighten: "lighten", recover: "recover", lightenWod: "wod" };

/** How the progress kept of a run names its adjustment. */
export const runAdjustmentCode = (kind: RunAdjustment) => CODES[kind];

export interface AdjustedRun {
  readonly session: Session;
  /** What a lightening changed, each once. */
  readonly changes: readonly AdjustedValue[];
  /** The names of the parts that an active recovery replaced. */
  readonly replaced: readonly string[];
}

/** Applies what the nights suggest. Nothing is saved before the end of the run, and the plan keeps its last change. */
export function runAdjust(
  session: Session,
  kind: RunAdjustment,
  movements: Movements,
  words: RunWords,
  newId: NewId,
): AdjustedRun {
  if (kind === "recover") {
    const description = words.run("Prep.Recovery.Part", String(SESSION_ADJUSTMENT_RECOVERY_MINUTES));
    const replaced = [...lettered(sessionRunPaced(session, movements))].map(([part, letter]) =>
      letter === null ? words.run("Run.Warmup") : `${partTextType(words, part)} ${letter}`,
    );
    return { session: sessionAdjustmentRecover(session, description, newId), changes: [], replaced };
  }
  const standardOf = (line: PartMovement) => runStandardOf(line, movements, words.movements);
  return { ...sessionAdjustmentLighten(session, kind === "lightenWod", standardOf), replaced: [] };
}

// --- The end of a run ---

/** The score of a WOD as it is typed; null for what its type does not ask. */
export interface RunScore {
  readonly rounds: string | null;
  readonly extraReps: string | null;
  /** The bar of the last round of an AMRAP. */
  readonly lastRoundState: "partial" | "full" | null;
  /** What was done of each line in the last round, in the order of the lines. */
  readonly lastRound: readonly (string | null)[];
  readonly outcome: ForTimeOutcome | null;
  readonly timeMinutes: string | null;
  readonly timeSeconds: string | null;
  /** The reps left to do at the cap. */
  readonly repsMissing: string | null;
  readonly totalReps: string | null;
}

export const newRunScore = (more: Partial<RunScore> = {}): RunScore => ({
  rounds: null,
  extraReps: null,
  lastRoundState: null,
  lastRound: [],
  outcome: null,
  timeMinutes: null,
  timeSeconds: null,
  repsMissing: null,
  totalReps: null,
  ...more,
});

/** The fields that `sessionInputScore` checks. */
export const runScoreFields = ({ lastRoundState, lastRound, ...score }: RunScore): PartFields =>
  newPartFields(null, {
    ...score,
    fullRound: lastRoundState === null ? null : lastRoundState === "full",
    movements: lastRound.map((done) => newLineFields("", { lastRound: done })),
  });

/** What is wrong with a score, in words: the tile of the last round it is about, or the message of the form. */
export function runScoreError(
  { run }: RunWords,
  { code, line }: Pick<FormError, "code" | "line">,
  tiles: readonly RunTile[],
): string {
  const tile = line === null ? undefined : tiles[line];
  if (tile) return run("LastRound.Error", tile.name, runCountOf(tile));
  return run(`Error.${(code.charAt(0).toUpperCase() + code.slice(1)) as Capitalize<SessionError>}`);
}

export interface RunScores {
  /** By the position of the part. */
  readonly scored: ReadonlyMap<number, SessionPart>;
  /** What was refused, a sentence each: "AMRAP A : Indique ton temps." */
  readonly refused: readonly string[];
}

/** Checks the score of every WOD among the steps done, `scores` being by the position of the part. */
export function runScores(
  session: Session,
  done: Iterable<number>,
  scores: ReadonlyMap<number, RunScore>,
  movements: Movements,
  words: RunWords,
  newId: NewId,
): RunScores {
  const steps = sessionRunSteps(session, movements);
  const letters = lettered(sessionRunPaced(session, movements));
  const scored = new Map<number, SessionPart>();
  const refused: string[] = [];
  for (const part of new Set([...done].flatMap((i) => steps[i]?.part ?? []))) {
    if (!sessionRunIsWod(part)) continue;
    const checked = sessionInputScore(part, runScoreFields(scores.get(part.position) ?? newRunScore()), newId);
    if (checked.scored) {
      scored.set(part.position, checked.scored);
      continue;
    }
    const { tiles } = tilesOf(part, movements);
    const name = `${partTextType(words, part)} ${letters.get(part) ?? ""}`;
    refused.push(...checked.errors.map((error) => `${name} : ${runScoreError(words, error, tiles)}`));
  }
  return { scored, refused };
}

/** What the run says of a step done, by its index in `sessionRunSteps`. */
export interface RunDone {
  readonly step: number;
  /** A set the run added: `step` is the one it follows. */
  readonly extra: boolean;
  readonly reps: number | null;
  readonly loadKg: Decimal | null;
  /** The seconds a loaded hold was held. */
  readonly seconds: number | null;
  readonly failed: boolean;
  readonly reserve: number | null;
  /** The name of the movement of its ladder the set was done with instead of the planned one. */
  readonly movement: string | null;
}

/** The variants used, by step: a movement of the ladder of the planned one only, on a set that can be scaled. */
export function runVariants(
  results: readonly RunDone[],
  steps: readonly RunStep[],
  boxCm: Decimal,
  movements: Movements,
  catalogue: MovementCatalogue,
): ReadonlyMap<number, RunVariant> {
  const variants = new Map<number, RunVariant>();
  const asked = new Set<number>();
  for (const { step: index, extra, movement } of results) {
    const step = steps[index];
    if (extra || movement === null || !step || !sessionRunCanScale(step) || asked.has(index)) continue;
    asked.add(index);
    const key = movementKeyOf(movement);
    const rung = runLadder(step, catalogue)?.find((m) => movementKeyOf(m.name) === key);
    const used = [...movements.values()].find((m) => m.nameKey === key);
    if (!rung || !used || key === movementKeyOf(step.movement)) continue;
    variants.set(index, { movementId: used.id, boxCm: rung.unit === "cm" ? boxCm : null });
  }
  return variants;
}

/** A run at its end, as the phone kept it. */
export interface RunEnd {
  /** `updatedAt` of the plan when the run began: its steps are those of that plan. */
  readonly plannedAt: string;
  /** In ms since 1970. */
  readonly startedAt: number | null;
  readonly endedAt: number | null;
  readonly results: readonly RunDone[];
  /** By the position of the part. */
  readonly scores: ReadonlyMap<number, RunScore>;
  readonly rpe: number | null;
  /** The duration typed on the summary. */
  readonly durationMinutes: number | null;
  readonly adjustment: RunAdjustment | null;
  /** The lines that a heavy day held at the last time. */
  readonly held?: readonly Rise[];
}

/** Why nothing was saved: `Run.Problem.*` of the site. */
export type RunProblem = "done" | "changed" | "score" | "empty";

export type SavedRun =
  | { readonly session: Session; readonly problem: null }
  | { readonly session: null; readonly problem: RunProblem; readonly scores: readonly string[] };

/** A plan whose day has come. */
export const runIsRunnable = (session: Session, today: Day) => session.isPlanned && session.performedOn <= today;

/**
 * Saves what was done, dated from the start of the run in the zone of the athlete. The records of its lifts then come from
 * `automaticPrsApply`, and the workout ticked on the summary is linked by the caller.
 */
export function runSave(
  planned: Session,
  end: RunEnd,
  now: string,
  { zone, boxCm }: { readonly zone: string; readonly boxCm: Decimal },
  movements: Movements,
  words: RunWords,
  newId: NewId,
): SavedRun {
  const refused = (problem: RunProblem, scores: readonly string[] = []) => ({ session: null, problem, scores });
  if (!runIsRunnable(planned, localTime(new Date(now), zone).day)) return refused("done");
  if (end.plannedAt !== planned.updatedAt) return refused("changed");
  const own = risesHeld(planned, end.held ?? []);
  const plan = end.adjustment ? runAdjust(own, end.adjustment, movements, words, newId).session : own;

  const variants = runVariants(end.results, sessionRunSteps(plan, movements), boxCm, movements, words.movements);
  const done = new Map<number, RunResult>();
  for (const result of end.results) {
    if (result.extra || done.has(result.step)) continue;
    done.set(result.step, { ...resultOf(result), variant: variants.get(result.step) ?? null });
  }
  const extras = end.results.filter((r) => r.extra).map((r) => ({ after: r.step, result: resultOf(r) }));
  const scores = runScores(plan, done.keys(), end.scores, movements, words, newId);
  if (scores.refused.length > 0) return refused("score", scores.refused);

  const at = Date.parse(now);
  const { endedAt, durationMinutes } = end;
  const startedAt = end.startedAt !== null && end.startedAt > 0 ? end.startedAt : null;
  const { day, time } = localTime(new Date(startedAt !== null && startedAt <= at ? startedAt : at), zone);
  const started = { on: day, at: `${time.slice(0, 5)}:00` };
  const finished = sessionRunFinish(plan, done, started, now, extras, scores.scored, movements, newId);
  if (!finished) return refused("empty");

  let session = sessionRate(finished, end.rpe, now);
  // The end was taken on the phone. A run kept for more than a day has no duration.
  const seconds = startedAt === null || endedAt === null ? 0 : Math.trunc((Math.min(endedAt, at) - startedAt) / 1000);
  if (seconds > 0 && seconds <= SESSION_MAX_DURATION_SECONDS)
    session = sessionTimeRun(session, seconds, now) ?? session;
  if (durationMinutes !== null && durationMinutes >= DURATION_LEAST && durationMinutes <= DURATION_MOST) {
    session = sessionTypeDuration(session, durationMinutes * 60, now) ?? session;
  }
  // The loads that were lightened are not those to go on from (#1366).
  if (end.adjustment) session = { ...session, adjustment: end.adjustment };
  return { session, problem: null };
}

const resultOf = ({ reps, loadKg, seconds, failed, reserve }: RunDone): RunResult =>
  newRunResult(reps, loadKg, {
    seconds: seconds === null ? null : Math.min(seconds, RENFO_PLANNER_MAX_HOLD_SECONDS),
    failed,
    repsInReserve: reserve !== null && RUN_RESERVES.includes(reserve) ? reserve : null,
  });
