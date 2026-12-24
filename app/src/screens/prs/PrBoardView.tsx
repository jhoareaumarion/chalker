import { EmptyState } from "../../components/EmptyState";
import { LiftGroup } from "../../components/LiftGroup";
import { LiftRow } from "../../components/LiftRow";
import type { PrBoardGroup, PrBoardRow } from "../../rules/pr-board";
import { REP_MAX_RECORD_REP_CHOICES } from "../../rules/rep-max-record";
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

export function PrBoardView({ groups, showsProgress }: { groups: readonly PrBoardGroup[]; showsProgress: boolean }) {
  return (
    <div className="stack">
      <h1>{texts("Board.Title")}</h1>
      <SectionTabs current="/prs" showsProgress={showsProgress} />
      {groups.length === 0 ? (
        <EmptyState picture="i-prs" title={texts("Board.Empty.Title")}>
          <p>{texts("Board.Empty.Text")}</p>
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
        </>
      )}
    </div>
  );
}
