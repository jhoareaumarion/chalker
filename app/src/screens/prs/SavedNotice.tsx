import { Alert } from "../../components/Alert";
import { Score } from "../../components/Score";
import type { Day } from "../../rules/days";
import type { Decimal } from "../../rules/decimal";
import { frenchDay, frenchNumber } from "../../rules/french";
import type { SavedRecord } from "../../rules/record-entry";
import { weightOfDayRatio } from "../../rules/weight-of-day";
import { recordTexts as texts } from "./recordTexts";

const amount = (kg: Decimal) => frenchNumber(kg, "0.##");
const load = (kg: Decimal) => texts("Load", amount(kg));
const shortDay = (day: Day) => frenchDay(day, "d MMM yyyy");

/** What a record just saved means, on the page of its lift (Lifts/Lift.cshtml). */
export function SavedNotice({ record, outcome, weightKg, today }: SavedRecord & { today: Day }) {
  const reps = `${record.reps}RM`;
  if (outcome.kind === "newPr") {
    const { previous } = outcome;
    return (
      <Alert kind="pr" role="status" title={texts("Saved.NewPr.Title")}>
        <Score unit={texts("Unit.Kg")}>{`${reps} · ${amount(record.loadKg)}`}</Score>
        {previous ? (
          <p className="gain">
            {texts(
              "Saved.NewPr.Gain",
              texts("Gain", amount(record.loadKg.minus(previous.loadKg))),
              load(previous.loadKg),
              shortDay(previous.performedOn),
            )}
          </p>
        ) : (
          <p>{texts("Saved.NewPr.First", reps)}</p>
        )}
        {weightKg && (
          <p className="num">
            {texts("Saved.NewPr.Ratio.Lead")}{" "}
            <strong>{texts("Ratio", frenchNumber(weightOfDayRatio(record.loadKg, weightKg), "0.00"))}</strong>{" "}
            {texts("Saved.NewPr.Ratio.Weight", frenchNumber(weightKg, "0.0"))}
          </p>
        )}
      </Alert>
    );
  }
  const { current } = outcome;
  const said = [load(current.loadKg), shortDay(current.performedOn)] as const;
  return (
    <Alert
      role="status"
      title={
        record.performedOn === today
          ? texts("Saved.Title", reps, load(record.loadKg))
          : texts("Saved.Title.Dated", reps, load(record.loadKg), shortDay(record.performedOn))
      }
    >
      {outcome.kind === "equalsCurrentPr" ? (
        <p>{texts("Saved.EqualsPr", ...said)}</p>
      ) : (
        <p>
          {texts("Saved.NotPr", ...said)}
          {outcome.wasPrAtItsDate && ` ${texts("Saved.PastPr")}`}
        </p>
      )}
    </Alert>
  );
}
