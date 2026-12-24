import { useState } from "react";
import { ActionBar } from "../../components/ActionBar";
import { ActionSheet } from "../../components/ActionSheet";
import { Button } from "../../components/Button";
import { EmptyState } from "../../components/EmptyState";
import { Icon } from "../../components/Icon";
import { LiftGroup } from "../../components/LiftGroup";
import { LiftRow } from "../../components/LiftRow";
import { LinkButton } from "../../components/LinkButton";
import type { PrBoardGroup, PrBoardRow } from "../../rules/pr-board";
import { REP_MAX_RECORD_REP_CHOICES } from "../../rules/rep-max-record";
import { LIFTS_CHOICE, PR_CHOICE } from "../plan/addresses";
import { pickerTexts } from "../plan/liftWords";
import { recordTexts } from "./recordTexts";
import { SectionTabs } from "./SectionTabs";
import { amount, numericDay, repsName, sourceText, texts } from "./words";

// The page of the tab « Haltéro » (Prs/Index.cshtml): the PR board.

/** Family names stay in English: the key of the catalogue, capitalised. */
const title = (family: string | null) =>
  family === null ? texts("Board.Others") : family.charAt(0).toUpperCase() + family.slice(1);

function Lift({ liftId, name, prs, attempts, source }: PrBoardRow) {
  const records = REP_MAX_RECORD_REP_CHOICES.map((reps, i) => {
    const pr = prs[i];
    const attempt = attempts.find((a) => a.reps === reps);
    const cell = { reps: repsName(reps), unit: texts("Unit.Kg") };
    return pr
      ? {
          ...cell,
          load: amount(pr.loadKg),
          date: numericDay(pr.performedOn),
          ...(attempt && { estimate: amount(attempt.estimateKg) }),
        }
      : cell;
  });
  return (
    <LiftRow href={`#/lifts/${liftId}`} lift={name} records={records} {...(source && { source: sourceText(source) })} />
  );
}

/** The way to « PR trouvés », while older sessions have PRs to add. */
function Offers({ count }: { count: number }) {
  return (
    <a className="card card-link row" href="#/records/offers">
      <span className="row-main">
        <span className="row-title">
          {recordTexts(count === 1 ? "Board.Offers.One" : "Board.Offers.Many", String(count))}
        </span>
        <span className="muted small">{recordTexts("Board.Offers.Text")}</span>
      </span>
      <Icon name="i-chevron" />
    </a>
  );
}

const record = (block: boolean) => (
  <LinkButton look="primary" block={block} icon="i-plus" href="#/prs/new">
    {recordTexts("Lift.Record")}
  </LinkButton>
);

export interface PrBoardViewProps {
  groups: readonly PrBoardGroup[];
  showsProgress: boolean;
  offers?: number;
}

/** « Prévoir »: the two kinds of session around a lift, the most likely one lowest, nearest the thumb. */
function Plan() {
  const [open, setOpen] = useState(false);
  return (
    <>
      <Button onClick={() => setOpen(true)}>{pickerTexts("Plan.Title")}</Button>
      <ActionSheet
        open={open}
        onClose={() => setOpen(false)}
        title={pickerTexts("Plan.Title")}
        choices={[
          {
            href: `#${PR_CHOICE}`,
            icon: "i-trophy",
            title: pickerTexts("Session.Title"),
            note: pickerTexts("Plan.Session.Text"),
          },
          {
            href: `#${LIFTS_CHOICE}`,
            icon: "i-dumbbell",
            title: pickerTexts("Plan.Renfo"),
            note: pickerTexts("Plan.Renfo.Text"),
          },
        ]}
      />
    </>
  );
}

export function PrBoardView({ groups, showsProgress, offers = 0 }: PrBoardViewProps) {
  return (
    <div className="stack">
      <h1>{texts("Board.Title")}</h1>
      <SectionTabs current="/prs" showsProgress={showsProgress} />
      {offers > 0 && <Offers count={offers} />}
      {groups.length === 0 ? (
        <EmptyState picture="i-prs" title={texts("Board.Empty.Title")}>
          <p>{texts("Board.Empty.Text")}</p>
          {record(true)}
        </EmptyState>
      ) : (
        <>
          <p className="muted small">{texts("Board.Intro")}</p>
          <ul className="stack-sm">
            {groups.map(({ family, rows }) => (
              <li key={family ?? "others"}>
                <LiftGroup name={title(family)}>
                  {rows.map((row) => (
                    <Lift key={row.liftId} {...row} />
                  ))}
                </LiftGroup>
              </li>
            ))}
          </ul>
          <ActionBar>
            <Plan />
            {record(false)}
          </ActionBar>
        </>
      )}
    </div>
  );
}
