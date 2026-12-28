import type { Decimal } from "./decimal";
import { type Movements, movementKeyOf } from "./movement";
import { movementCatalogueFind } from "./movement-catalogue";
import { prAttemptsIsAttempt } from "./pr-attempts-rules";
import { type RepsTarget, renfoTargetOf } from "./renfo-target";
import {
  type RunAdjustment,
  type RunBlock,
  type RunWod,
  runAdjustmentCode,
  runSearchAdds,
  runSetRests,
  runWods,
} from "./run-model";
import {
  type RunRung,
  type RunWodTile,
  runPartName,
  runRungs,
  runScoreTitle,
  runStepOthers,
  runStepSide,
  runStepSkillset,
  runWodName,
  runWodTarget,
  runWodTiles,
} from "./run-text";
import type { RunWords } from "./run-words";
import type { Session, SessionPart } from "./session";
import { sessionEquipmentUsesBar } from "./session-equipment";
import { type RunStep, type RunStepKind, sessionRunIsWod } from "./session-run";
import { sessionRunIsMaxSet, sessionRunRounds } from "./session-run-rules";
import { type WodClock, wodClockOf } from "./wod-clock";

// Pages/Sessions/Run.cshtml: the `data-` attributes the page gives run.js, all that a run needs of its plan. Nothing here
// changes during the run: what does is in run-progress.ts.

/** Why the run added a set: the same load again, a lighter one, or the next load of the search of a first max. */
export type AddedHow = "retry" | "lowered" | "search";

/** A step as the run plays it, one of the plan or one the run added. */
export interface PlayedStep {
  readonly kind: RunStepKind;
  /** The movement, the rest, the part of a text or the WOD. */
  readonly name: string;
  /** Its text, what a WOD asks for, or the quantities that are neither a load nor a time. */
  readonly detail: string;
  readonly reps: number | null;
  /** A set of max reps: its reps are said once it is done. */
  readonly isMax?: true;
  /** The reps a set of a proposed Renfo aims at. */
  readonly target?: RepsTarget;
  /** The last working set of its movement in a proposed Renfo: its reps in reserve are asked once it is done. */
  readonly isRated?: true;
  /** "arm" or "leg" when the reps are those of each side. */
  readonly side: string | null;
  readonly loadKg: Decimal | null;
  readonly loadable: boolean;
  readonly pair: boolean;
  readonly usesBar: boolean;
  /** A set of a Force part, which can fail. */
  readonly isForce: boolean;
  readonly isWarmup: boolean;
  /** A work set of a PR attempt, which gets an advice when it fails. */
  readonly isAttempt: boolean;
  /** For a set of the search of a first max, the kg to add after it by the reps in reserve. */
  readonly searchAdds: readonly Decimal[] | null;
  /** For a WOD, until its clock stops by itself. */
  readonly seconds: number | null;
  /** The clock of a WOD; null for any other step. */
  readonly clock: WodClock | null;
  /** The longest a loaded hold is timed for. */
  readonly maxSeconds: number | null;
  /** The seconds it is planned to take. */
  readonly cost: number;
  readonly betweenParts: boolean;
  readonly betweenSets: boolean;
  /** From 1. */
  readonly round: number;
  /** The rounds of its part; null for a single one. */
  readonly rounds: number | null;
  readonly skillset: string | null;
  /** The ladder of scaling, the easiest first, and the place of the planned movement on it, from 0. */
  readonly rungs: readonly RunRung[] | null;
  readonly rung: number | null;
  readonly added: { readonly how: AddedHow | "rest"; readonly moreKg: Decimal | null } | null;
}

export interface RunPlanPart {
  readonly part: SessionPart;
  readonly title: string;
  /** Its letter, or « Éch. ». */
  readonly short: string;
  readonly steps: readonly PlayedStep[];
  /** Whether it searches for a first max: the run asks the reps left after each set of 3. */
  readonly searches: boolean;
  /** What the score of a WOD asks, its heading, and its movements on the summary; null for any other part. */
  readonly wod: (RunWod & { readonly scoreTitle: string; readonly movements: readonly RunWodTile[] }) | null;
}

export interface RunPlan {
  readonly parts: readonly RunPlanPart[];
  /** The name of a rest, for those the run adds. */
  readonly restName: string;
  readonly settings: RunSettings;
}

/** The settings of the athlete. */
export interface RunSettings {
  /** The seconds to get ready before a timed effort. */
  readonly countdownSeconds: number;
  readonly barKg: number;
  readonly boxCm: Decimal;
}

/** The run of these blocks (`runBlocks`). `skillsets` is `renfoPlannerSkillsets` of the skills the session is for. */
export function runPlanOf(
  blocks: readonly RunBlock[],
  movements: Movements,
  settings: RunSettings,
  adjustment: RunAdjustment | null,
  skillsets: Readonly<Record<string, string>>,
  words: RunWords,
): RunPlan {
  const wods = runWods(blocks, movements);
  const parts = blocks.map((block, index): RunPlanPart => {
    const { part, letter } = block;
    const title = runPartName(words, block, adjustment);
    // A lightened session is not one to go past.
    const aims = adjustment !== "lighten";
    const steps = stepsOf(block, title, movements, skillsets, words, aims);
    const wod = wods.find((w) => w.index === index);
    return {
      part,
      title,
      short: letter ?? words.run("Run.Warmup.Short"),
      steps,
      searches: steps.some((step) => step.searchAdds !== null),
      wod: wod
        ? {
            ...wod,
            scoreTitle: runScoreTitle(words, wod.part, letter),
            movements: runWodTiles(words, wod.part, movements),
          }
        : null,
    };
  });
  // Asked once a movement, after its last set.
  const last = new Map(parts.flatMap(({ steps }) => steps.flatMap((step) => (step.target ? [[step.name, step]] : []))));
  const rated = new Set(last.values());
  return {
    parts: parts.map((part) => ({
      ...part,
      steps: part.steps.map((step) => (rated.has(step) ? { ...step, isRated: true as const } : step)),
    })),
    restName: words.run("Run.Rest"),
    settings,
  };
}

function stepsOf(
  { part, steps }: RunBlock,
  title: string,
  movements: Movements,
  skillsets: Readonly<Record<string, string>>,
  words: RunWords,
  aims: boolean,
): readonly PlayedStep[] {
  const rounds = sessionRunRounds(part);
  const isAttempt = part.type === "strength" && prAttemptsIsAttempt(part);
  return steps.map((step): PlayedStep => {
    const { kind, movement, force } = step;
    const wod = kind === "wod" && sessionRunIsWod(part) ? part : null;
    const clock = wod && wodClockOf(wod);
    const rungs = runRungs(words, step);
    const own = movementKeyOf(movement ?? "");
    const target = aims ? targetOf(step, words) : null;
    const name =
      kind === "rest"
        ? words.run("Run.Rest")
        : kind === "free"
          ? title
          : wod
            ? runWodName(words, wod)
            : (movement ?? "");
    return {
      kind,
      name,
      detail: kind === "free" ? (part.description ?? "") : wod ? runWodTarget(words, wod) : runStepOthers(step),
      reps: step.reps,
      ...(sessionRunIsMaxSet(step) && { isMax: true as const }),
      ...(target && { target }),
      side: runStepSide(words, step),
      loadKg: step.loadKg,
      loadable: step.loadable,
      pair: step.pair,
      usesBar: sessionEquipmentUsesBar(step, movements, words.movements),
      isForce: kind === "set" && force !== null,
      isWarmup: force?.isWarmup === true,
      isAttempt: isAttempt && force?.isWarmup === false,
      searchAdds: runSearchAdds(step, movements, words.movements),
      seconds: clock?.seconds ?? step.seconds,
      clock,
      maxSeconds: step.maxSeconds,
      cost: step.cost,
      betweenParts: step.betweenParts,
      betweenSets: step.betweenSets,
      round: step.round,
      rounds: rounds > 1 ? rounds : null,
      skillset: runStepSkillset(step, skillsets),
      rungs,
      rung: rungs ? rungs.findIndex((r) => movementKeyOf(r.name) === own) : null,
      added: null,
    };
  });
}

/** Only a set counted in reps, not of a warm-up, has one; the reps of a power movement stay fast, whatever the others do. */
function targetOf({ part, kind, movement, reps, line }: RunStep, { plan, movements }: RunWords): RepsTarget | null {
  const isWork = kind === "set" && part.type === "accessory" && !part.isWarmup && line?.isWarmup !== true;
  if (!isWork || movement === null || reps === null) return null;
  if (movementCatalogueFind(movements, movementKeyOf(movement))?.power) return null;
  return renfoTargetOf(part.description, movement, reps, plan);
}

/** What the progress of a run is kept under: another plan, or other steps, start another run. */
export function runProgressKey(
  { id, updatedAt }: Session,
  blocks: readonly RunBlock[],
  adjustment: RunAdjustment | null,
  isHeld = false,
): string {
  const rests = runSetRests(blocks);
  const changed = [...(adjustment ? [runAdjustmentCode(adjustment)] : []), ...(isHeld ? ["held"] : [])];
  return [id, updatedAt, ...(rests > 0 ? [rests] : []), ...changed].join(":");
}
