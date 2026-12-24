import { useState } from "react";
import { catalogues } from "../../catalogues";
import { useToday } from "../../clock";
import { ActionBar } from "../../components/ActionBar";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { readPlan } from "../../data/plan";
import { useData } from "../../data/useData";
import { BACK, openInPlace } from "../../navigation";
import { page } from "../../page";
import { planStepsOf } from "../../rules/plan-steps";
import { newStepsProposalEntry, type StepsEntry } from "../../rules/steps-flow";
import type { Database } from "../../storage/database";
import { newId } from "../../storage/ids";
import { Entry } from "../entry/Entry";
import { planStepsNow, proposalTexts as texts } from "../entry/proposal";
import { readSavedParts, texts as stepsTexts } from "../entry/source";
import { askedBy, PROPOSAL, proposalAddress, RENFO_CHOICE } from "./addresses";

/** What the entry of a proposed Renfo begins with; null when nothing can be done for these skills in this place. */
async function readProposal(
  data: Database,
  skills: string,
  area: string,
  types: string,
  today: string,
): Promise<StepsEntry | null> {
  const asked = askedBy({ skills, area, types });
  const plan = await readPlan(data, asked, today);
  if (!plan) return null;
  const read = { ...(await readSavedParts(data, today)), benchmarks: catalogues.benchmarks };
  const made = planStepsOf(plan, read, planStepsNow(), newId);
  if (!made?.summary) return null;
  const proposal = {
    skills: plan.skills.map(({ key }) => key),
    types: plan.types,
    lifts: [],
    area: asked.area,
    day: today,
    summary: made.summary,
  };
  return newStepsProposalEntry(made.parts, texts("Filled.Skills"), proposalAddress(proposal), proposal);
}

/** The Renfo proposed for the skills of the address, to adjust, then to plan. */
function Proposal({ skills, area, types }: { skills: string; area: string; types: string }) {
  const read = useData(readProposal, skills, area, types, useToday());
  if (read === undefined) return null;
  return read ? <Opened asked={read} /> : <Nothing />;
}

/** As it was when it was opened: the data and the day move on while it is adjusted. */
function Opened({ asked }: { asked: StepsEntry }) {
  const [first] = useState(asked);
  return <Entry asked={first} />;
}

function Nothing() {
  return (
    <div className="stack">
      <div className="stack-sm">
        <p className="eyebrow">{stepsTexts("Filled.Skills.Eyebrow")}</p>
        <BackTitle href={BACK} title={stepsTexts("Steps.Summary.Title")} />
      </div>
      <Alert kind="error" role="alert">
        {texts("Plan.Nothing")}
      </Alert>
      <ActionBar>
        <Button look="primary" onClick={() => openInPlace((address) => address !== RENFO_CHOICE, RENFO_CHOICE)}>
          {texts("Plan.Nothing.Back")}
        </Button>
      </ActionBar>
    </div>
  );
}

export default page(PROPOSAL, Proposal);
