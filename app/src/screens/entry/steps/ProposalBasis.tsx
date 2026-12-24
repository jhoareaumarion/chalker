import { type ReactNode, useState } from "react";
import { catalogues } from "../../../catalogues";
import { ConfirmDialog } from "../../../components/ConfirmDialog";
import { Icon } from "../../../components/Icon";
import { open, openInPlace, places } from "../../../navigation";
import { trainingAreaNamed } from "../../../rules/place-catalogue-rules";
import type { StepsProposal } from "../../../rules/steps-flow";
import { planTexts } from "../../../texts/texts";
import { correctTexts } from "../../correct/words";
import { planTypesAddress, proposalAddress, RENFO_CHOICE } from "../../plan/addresses";
import { useAction } from "../../prs/useAction";
import { proposalTexts } from "../proposal";
import { StepLink } from "../StepLink";
import { useStep } from "../step";

const TYPES = {
  base: "Plan.Part.Type.Base",
  strength: "Plan.Part.Type.Strength",
  transfer: "Plan.Part.Type.Transfer",
} as const;

/** The name of a type of work: « Force ». */
export const typeName = (type: string | undefined) => planTexts(TYPES[type as keyof typeof TYPES] ?? TYPES.base);

/** How long the proposal is, as it was made. */
export function ProposalBasis({ proposal: { summary } }: { proposal: StepsProposal }) {
  const [minutes, warmup, movements] = [summary.minutes, summary.warmupMinutes, summary.movements].map(String) as [
    string,
    string,
    string,
  ];
  return (
    <>
      <p>
        <strong>
          {summary.warmupMinutes > 0
            ? proposalTexts("Plan.Summary", minutes, warmup, movements)
            : proposalTexts("Plan.Summary.NoWarmup", minutes, movements)}
        </strong>
      </p>
      <p className="hint">{proposalTexts("Plan.Hint")}</p>
    </>
  );
}

/** The rows of the summary: `children` for its date, then the place and the type of work, which lead to another proposal. */
export function ProposalRows({ proposal, children }: { proposal: StepsProposal; children: ReactNode }) {
  const { proposal: own } = useStep();
  const { skills, types, area, lifts } = proposal;
  const [asked, setAsked] = useState<(() => void) | null>(null);
  const { busy, run } = useAction();
  // Only a Renfo for skills has a place and a type of work.
  if (skills.length === 0 || lifts.length > 0) return <ul className="list">{children}</ul>;
  const nameOf = (key: string) => catalogues.skills.byKey.get(key)?.name ?? key;

  const choosePlace = () => openInPlace((address) => address !== RENFO_CHOICE, RENFO_CHOICE);
  const chooseTypes = () => open(planTypesAddress(proposal));
  /** The proposal as it was made is there again under the types, for « Retour sans changer ». */
  const chooseTypesAnew = () => {
    const here = places.get().at(-1)?.address;
    openInPlace((address) => address === here, proposalAddress(proposal));
    chooseTypes();
  };
  // What was changed is lost: another proposal does not hold it.
  const leave = (now: () => void, anew: () => void) => {
    if (own?.changed) setAsked(() => anew);
    else now();
  };
  return (
    <>
      <ul className="list">
        {children}
        {area !== null && (
          <RowLink
            title={proposalTexts("Plan.Row.Area")}
            notes={[trainingAreaNamed(catalogues.places, area) ?? ""]}
            onOpen={() => leave(choosePlace, choosePlace)}
          />
        )}
        <RowLink
          title={proposalTexts("Plan.Types.Title")}
          notes={skills.map((key) => proposalTexts("Plan.Row.Type", nameOf(key), typeName(types[key])))}
          onOpen={() => leave(chooseTypes, chooseTypesAnew)}
        />
      </ul>
      <ConfirmDialog
        open={asked !== null}
        onClose={() => setAsked(null)}
        title={correctTexts("Edit.Leave")}
        confirm={{
          text: correctTexts("Edit.Ok"),
          look: "danger-solid",
          busy,
          onClick: () =>
            run(async () => {
              await own?.forget();
              asked?.();
            }),
        }}
      >
        {null}
      </ConfirmDialog>
    </>
  );
}

function RowLink({ title, notes, onOpen }: { title: string; notes: readonly string[]; onOpen: () => void }) {
  return (
    <li>
      <StepLink className="row" onOpen={onOpen}>
        <span className="row-main">
          <span className="row-title">{title}</span>
          {notes.map((note) => (
            <span key={note}>
              <br />
              <span className="muted small num">{note}</span>
            </span>
          ))}
        </span>
        <Icon name="i-chevron" />
      </StepLink>
    </li>
  );
}
