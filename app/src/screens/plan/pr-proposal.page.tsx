import { catalogues } from "../../catalogues";
import { useToday } from "../../clock";
import { readPlanSetup } from "../../data/plan";
import { useData } from "../../data/useData";
import { page } from "../../page";
import type { Day } from "../../rules/days";
import { proposedParts } from "../../rules/plan-steps";
import { prPlanOf, prPlanProposal } from "../../rules/pr-plan";
import { RENFO_PLANNER_WARMUP_SECONDS } from "../../rules/renfo-planner";
import { newStepsProposalEntry, type StepsEntry } from "../../rules/steps-flow";
import type { Database } from "../../storage/database";
import { newId } from "../../storage/ids";
import { planStepsNow, proposalTexts as texts } from "../entry/proposal";
import { readSavedParts } from "../entry/source";
import { PR_CHOICE, PR_PROPOSAL, picksOf, prProposalAddress } from "./addresses";
import { Opened, Refused } from "./Proposed";

/** What the entry of a PR session begins with; null unless its lifts make one. */
async function readPrProposal(data: Database, asked: string, today: Day): Promise<StepsEntry | null> {
  const picks = picksOf(asked.split(","));
  const setup = await readPlanSetup(data, today);
  const plan = prPlanOf({ ...setup.data, movements: [...setup.data.movements.values()] }, picks, newId);
  if (!plan) return null;
  const read = { ...(await readSavedParts(data, today)), benchmarks: catalogues.benchmarks };
  const parts = proposedParts(prPlanProposal(setup, plan.picks), read, planStepsNow(), newId);
  if (!parts) return null;
  const warmupMinutes = RENFO_PLANNER_WARMUP_SECONDS / 60;
  const proposal = {
    skills: [],
    types: {},
    lifts: [],
    picks,
    area: null,
    day: today,
    summary: { minutes: plan.picks.reduce((sum, p) => sum + p.capMinutes, warmupMinutes), warmupMinutes, movements: 0 },
  };
  return newStepsProposalEntry(parts, texts("Filled.Pr"), prProposalAddress(picks), proposal);
}

/** The PR session of the lifts of the address, to adjust, then to plan. */
function PrProposal({ picks }: { picks: string }) {
  const read = useData(readPrProposal, picks, useToday());
  if (read === undefined) return null;
  return read ? <Opened asked={read} /> : <Refused choice={PR_CHOICE} />;
}

export default page(PR_PROPOSAL, PrProposal);
