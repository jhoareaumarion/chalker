import { catalogues } from "../../catalogues";
import { localNow } from "../../clock";
import { readPlan } from "../../data/plan";
import { useData } from "../../data/useData";
import type { Day } from "../../rules/days";
import type { Draw } from "../../rules/plan-draw";
import type { Plan } from "../../rules/plan-proposal";
import { type PlanStepsMoved, type PlanStepsNow, planStepsMove } from "../../rules/plan-steps";
import type { StepsSource } from "../../rules/session-steps";
import type { StepsEntry, StepsProposal } from "../../rules/steps-flow";
import type { Database } from "../../storage/database";
import planFr from "../../texts/plan.fr.json";
import { reader } from "../../texts/texts";
import { readSavedParts } from "./source";

/** The texts of a proposed session and of what it is chosen from, by the keys of the site. */
export const proposalTexts = reader(planFr);

export function planStepsNow(): PlanStepsNow {
  const { day, time } = localNow();
  return { now: new Date().toISOString(), localNow: `${day}T${time.slice(0, 5)}:00` };
}

interface PlanRead {
  readonly plan: Plan;
  readonly source: StepsSource;
}

async function readFor(
  data: Database,
  skills: readonly string[],
  types: readonly string[],
  lifts: readonly string[],
  area: string | null,
  day: Day | null,
): Promise<PlanRead | null> {
  if (day === null) return null;
  const asked = { skills, types: Object.fromEntries(skills.map((key, i) => [key, types[i] ?? ""])), lifts, area };
  const plan = await readPlan(data, asked, day);
  return plan && { plan, source: (await readSavedParts(data, day)).source };
}

const NONE: readonly string[] = [];

/** What gives another movement to a line of a proposed part; undefined until the data is read. Null for no proposal. */
export function useMove(proposal: StepsProposal | null) {
  const { skills = NONE, types = {}, lifts = NONE, area = null, day = null } = proposal ?? {};
  const read = useData(
    readFor,
    skills,
    skills.map((key) => types[key] ?? ""),
    lifts,
    area,
    day,
  );
  if (read === undefined) return undefined;
  return (
    parts: StepsEntry["parts"],
    at: { readonly part: number; readonly block?: number | undefined; readonly line?: number | undefined },
    next: string | Draw,
  ): PlanStepsMoved =>
    read &&
    planStepsMove(
      read.plan,
      parts,
      { part: at.part, block: at.block ?? 0, line: at.line ?? 0 },
      next,
      { source: read.source, benchmarks: catalogues.benchmarks },
      planStepsNow(),
    );
}

/** One of them, whichever. */
export const atRandom: Draw = (count) => Math.floor(Math.random() * count);
