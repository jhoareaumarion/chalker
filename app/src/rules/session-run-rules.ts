import { partMovementIsMaxSet, type SessionPart, sessionPartBlocks } from "./session";
import type { RunStep } from "./session-run";

// SessionRun.cs: what a run says of a part and of a step. The steps are in session-run-steps.ts, its end in
// session-run-finish.ts.

/** The most sets a run adds after failed attempts. */
export const SESSION_RUN_MAX_EXTRAS = 10;

/** The rounds a part is done in, counted through its blocks: "round 4 of 5". A WOD repeated is done `times` times. */
export const sessionRunRounds = (part: SessionPart): number =>
  part.type === "accessory" ? sessionPartBlocks(part).reduce((sum, block) => sum + block.rounds, 0) : part.times;

/** A set of max reps of a Renfo: the run asks how many were done. */
export const sessionRunIsMaxSet = ({ part, kind, line }: RunStep): boolean =>
  kind === "set" && line !== null && partMovementIsMaxSet(part, line);

/** A set of reps of a Renfo can be scaled up or down along a ladder of the catalogue. */
export const sessionRunCanScale = (step: RunStep): step is RunStep & { readonly movement: string } =>
  step.kind === "set" &&
  (step.reps !== null || sessionRunIsMaxSet(step)) &&
  step.movement !== null &&
  step.part.type === "accessory" &&
  !step.part.isWarmup;
