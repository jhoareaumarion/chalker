import { useState } from "react";
import { useToday } from "../../clock";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { LinkButton } from "../../components/LinkButton";
import { Pick } from "../../components/Pick";
import { Picks } from "../../components/Picks";
import { RenfoTypePictogram } from "../../components/RenfoTypePictogram";
import { type Skillset, skillsetClass } from "../../components/skillset";
import { readPlan } from "../../data/plan";
import { forgotten, NEW_SESSION } from "../../data/sessionDrafts";
import { useData } from "../../data/useData";
import { BACK, openInPlace } from "../../navigation";
import { page } from "../../page";
import type { Plan } from "../../rules/plan-proposal";
import { type PlanTypeReason, type PlanTypeRow, planTypesRows } from "../../rules/plan-types";
import { PRESCRIPTION_BASE, PRESCRIPTION_STRENGTH } from "../../rules/renfo-planner";
import type { RenfoType } from "../../rules/renfo-planner-rules";
import { skillTextStanding } from "../../rules/skill-text";
import type { Database } from "../../storage/database";
import { ClassEyebrow } from "../bookings/ClassEyebrow";
import { proposalTexts as texts } from "../entry/proposal";
import { typeName } from "../entry/steps/ProposalBasis";
import { useAction } from "../prs/useAction";
import { skillPageTexts } from "../skills/texts";
import { askedBy, proposalAddress, TYPES } from "./addresses";

const readTypes = async (data: Database, skills: string, area: string, types: string, today: string) => ({
  data,
  plan: await readPlan(data, askedBy({ skills, area, types }), today),
});

/** PlanTypes.cshtml: the type of work of each skill of a proposed Renfo. */
function PlanTypes({ skills, area, types }: { skills: string; area: string; types: string }) {
  const read = useData(readTypes, skills, area, types, useToday());
  if (!read) return null;
  if (!read.plan) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={texts("Plan.Types.Title")} />
        <Alert kind="error">{texts("Plan.Nothing")}</Alert>
      </div>
    );
  }
  return <Choice plan={read.plan} data={read.data} />;
}

function Choice({ plan, data }: { plan: Plan; data: Database }) {
  const [types, setTypes] = useState<Plan["types"]>(plan.types);
  const { busy, run } = useAction();
  const again = async () => {
    await data.write(forgotten(NEW_SESSION));
    const address = proposalAddress({
      skills: plan.skills.map(({ key }) => key),
      types,
      area: plan.area?.key ?? null,
    });
    openInPlace((open) => open.startsWith("/sessions/plan/"), address);
  };
  return (
    <form
      className="stack"
      onSubmit={(event) => {
        event.preventDefault();
        run(again);
      }}
    >
      <ClassEyebrow>{texts("Plan.Types.Eyebrow")}</ClassEyebrow>
      <BackTitle href={BACK} title={texts("Plan.Types.Title")} />
      <p className="muted">{texts("Plan.Types.Intro")}</p>
      {planTypesRows(plan).map((row) => (
        <Types
          key={row.skill.key}
          row={row}
          chosen={types[row.skill.key] ?? row.type}
          onChoose={(type) => setTypes({ ...types, [row.skill.key]: type })}
        />
      ))}
      <details>
        <summary>{texts("Plan.Types.Help")}</summary>
        {(["base", "strength", "transfer"] as const).map((type) => (
          <p key={type} className="hint">
            <strong>{typeName(type)}</strong>
            {` : ${texts(`Plan.Types.Help.${type}`)}`}
          </p>
        ))}
      </details>
      <p className="hint">{texts("Plan.Types.Lost")}</p>
      <Button type="submit" look="primary" block busy={busy}>
        {texts("Plan.Types.Submit")}
      </Button>
      <LinkButton href={BACK} block>
        {texts("Plan.Types.Cancel")}
      </LinkButton>
    </form>
  );
}

const countOf = (type: RenfoType) => {
  if (type === "transfer") return texts("Plan.Types.Count.Transfer");
  const { sets, reps } = type === "base" ? PRESCRIPTION_BASE : PRESCRIPTION_STRENGTH;
  return `${sets} × ${reps}`;
};

function whyOf(reason: PlanTypeReason): string {
  if (reason.why === "noMax") return texts("Plan.Types.Why.noMax", reason.lift);
  if (reason.why === "longGoal") return texts("Plan.Types.Why.longGoal", String(reason.goal));
  return texts(`Plan.Types.Why.${reason.why}`);
}

interface TypesProps {
  row: PlanTypeRow;
  chosen: RenfoType;
  onChoose: (type: RenfoType) => void;
}

function Types({ row: { skill, state, level, types, strong, proposed, reason }, chosen, onChoose }: TypesProps) {
  const skillset = skill.skillset as Skillset;
  return (
    <fieldset className={`field ${skillsetClass(skillset)}`} aria-describedby={`why-${skill.key}`}>
      <legend className="label">
        {skill.name} <span className="muted small">{skillTextStanding(skill, state, level, skillPageTexts)}</span>
      </legend>
      <Picks {...(types.length === 3 && { look: "three" as const })}>
        {types.map((type) => (
          <Pick
            key={type}
            oneOf={`type-${skill.key}`}
            name={typeName(type)}
            picture={<RenfoTypePictogram type={type} skillset={skillset} />}
            count={countOf(type)}
            note={texts(`Plan.Types.Note.${type}`)}
            checked={type === chosen}
            disabled={type === "strength" && !strong}
            onChange={() => onChoose(type)}
          />
        ))}
      </Picks>
      <p className="hint" id={`why-${skill.key}`}>
        {texts("Plan.Types.Proposal", typeName(proposed), whyOf(reason))}
      </p>
    </fieldset>
  );
}

export default page(TYPES, PlanTypes);
