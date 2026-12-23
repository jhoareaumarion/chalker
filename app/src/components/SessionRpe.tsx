import { type Rpe, RpeChip, rpeWords } from "./RpeChip";

/** The effort of a session in the block « Effort » of its page: « RPE 7 Assez difficile ». */
export function SessionRpe({ rpe }: { rpe: Rpe }) {
  return (
    <p className="effort-rpe">
      <RpeChip rpe={rpe} alone={false} /> <span>{rpeWords(rpe)}</span>
    </p>
  );
}
