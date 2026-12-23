import { trainingTexts } from "../texts/texts";
import { classes } from "./classes";
import { MaxTag } from "./MaxTag";

export interface PrTry {
  /** « 1RM ». */
  reps: string;
  /** The record: « 105 kg ». */
  record: string;
  /** What the last sets say is possible: « 110 kg ». */
  estimate: string;
  /** « +5 % ». */
  gain?: string;
}

/** « 1RM  105 kg → ≈ 110 kg », one line per rep count. */
export function PrTryCounts({ tries }: { tries: readonly PrTry[] }) {
  return (
    <dl className={classes("pr-try-counts", tries.some(({ gain }) => gain) && "pr-try-gains")}>
      {tries.map(({ reps, record, estimate, gain }) => (
        <div key={reps}>
          <dt>{reps}</dt>
          <dd className="num">
            <span className="visually-hidden">{trainingTexts("Try.Current")} </span>
            {record} <span aria-hidden="true">{"→"}</span>
            <span className="visually-hidden">{trainingTexts("Try.Possibly")} </span>{" "}
            <MaxTag from="estimate" load={estimate} />
          </dd>
          {gain && <dd className="prog-gain num">{gain}</dd>}
        </div>
      ))}
    </dl>
  );
}
