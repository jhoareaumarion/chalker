import { catalogues } from "../../catalogues";
import { useToday } from "../../clock";
import { readPlan } from "../../data/plan";
import { useData } from "../../data/useData";
import { page } from "../../page";
import type { Day } from "../../rules/days";
import { planStepsOf } from "../../rules/plan-steps";
import { newStepsProposalEntry, type StepsEntry } from "../../rules/steps-flow";
import type { Database } from "../../storage/database";
import { newId } from "../../storage/ids";
import { planStepsNow, proposalTexts as texts } from "../entry/proposal";
import { readSavedParts } from "../entry/source";
import { LIFTS_CHOICE, LIFTS_PROPOSAL, liftsProposalAddress } from "./addresses";
import { Opened, Refused } from "./Proposed";

/** What the entry of a Renfo for lifts begins with; null unless they make one. */
async function readLiftsProposal(data: Database, asked: string, today: Day): Promise<StepsEntry | null> {
  const lifts = asked.split(",");
  const plan = await readPlan(data, { skills: [], types: {}, lifts, area: null }, today);
  if (!plan) return null;
  const read = { ...(await readSavedParts(data, today)), benchmarks: catalogues.benchmarks };
  const made = planStepsOf(plan, read, planStepsNow(), newId);
  if (!made?.summary) return null;
  const proposal = { skills: [], types: {}, lifts, area: null, day: today, summary: made.summary };
  return newStepsProposalEntry(made.parts, texts("Filled.Lifts"), liftsProposalAddress(lifts), proposal);
}

/** The Renfo proposed for the lifts of the address, to adjust, then to plan. */
function LiftsProposal({ ids }: { ids: string }) {
  const read = useData(readLiftsProposal, ids, useToday());
  if (read === undefined) return null;
  return read ? <Opened asked={read} /> : <Refused choice={LIFTS_CHOICE} />;
}

export default page(LIFTS_PROPOSAL, LiftsProposal);
