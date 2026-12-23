import { trainingTexts } from "../texts/texts";

/** What an adjustment changes in a session: « 100 → 75 kg ». */
export function AdjustedValue({ from, to }: { from: string; to: string }) {
  return (
    <span className="adj">
      <del>{from}</del>
      <span className="visually-hidden"> {trainingTexts("Becomes")} </span>
      <span aria-hidden="true">{" → "}</span>
      <strong>{to}</strong>
    </span>
  );
}
