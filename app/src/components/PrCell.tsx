import { trainingTexts } from "../texts/texts";
import { classes } from "./classes";
import { MaxTag } from "./MaxTag";

export interface PrCellProps {
  /** « 1RM ». */
  reps: string;
  /** « 102,5 »; not given when there is no record. */
  load?: string;
  unit: string;
  /** « 14/11/2026 ». */
  date?: string;
  /** What the last sets say is possible: « 110 ». */
  estimate?: string;
}

/** The record of a lift for one rep count, in a <dl>. */
export function PrCell({ reps, load, unit, date, estimate }: PrCellProps) {
  return (
    <div className={classes("pr-cell", !load && "is-empty")}>
      <dt>{reps}</dt>
      {load ? (
        <dd className="pr-cell-load">
          {load} <small>{unit}</small>
        </dd>
      ) : (
        <dd className="pr-cell-load">
          <span aria-hidden="true">{"-"}</span>
          <span className="visually-hidden">{trainingTexts("Record.None")}</span>
        </dd>
      )}
      {date && <dd className="pr-cell-date">{date}</dd>}
      {estimate && (
        <dd className="pr-cell-try">
          <MaxTag from="estimate" load={estimate} spokenUnit={unit} />
        </dd>
      )}
    </div>
  );
}
