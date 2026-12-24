import { trainingTexts } from "../texts/texts";

export interface LiftMaxProps {
  /** « 180 kg ». */
  max: string;
  /** « (3RM) », when it is estimated; blank for an estimate whose source is not said. */
  estimatedFrom?: string | undefined;
}

/** « 1RM 180 kg », or « 1RM ≈ 121 kg (3RM) ». */
export function LiftMax({ max, estimatedFrom }: LiftMaxProps) {
  return (
    <p className="lift-max">
      {trainingTexts("Max")}{" "}
      {estimatedFrom !== undefined && (
        <>
          <span aria-hidden="true">{"≈\u00a0"}</span>
          <span className="visually-hidden">{trainingTexts("Max.About")} </span>
        </>
      )}
      {max}
      {estimatedFrom !== undefined && (
        <>
          {" "}
          <span>{estimatedFrom}</span>
        </>
      )}
    </p>
  );
}
