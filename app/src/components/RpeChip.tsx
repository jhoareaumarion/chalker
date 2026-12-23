import { trainingTexts } from "../texts/texts";

/** The effort of a session, from 1 to 10. */
export type Rpe = 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10;

/** « Assez difficile ». */
export const rpeWords = (rpe: Rpe) => trainingTexts(`Rpe.Label.${rpe}`);

/** The effort an athlete gave to a session: « RPE 7 ». Its word is hidden, or beside it when it is not `alone`. */
export function RpeChip({ rpe, alone = true }: { rpe: Rpe; alone?: boolean }) {
  return (
    <span className={`rpe-chip rpe-${rpe} num`} title={alone ? rpeWords(rpe) : undefined}>
      {trainingTexts("Rpe.Chip", String(rpe))}
      {alone && <span className="visually-hidden">{trainingTexts("Rpe.Chip.Words", rpeWords(rpe))}</span>}
    </span>
  );
}
