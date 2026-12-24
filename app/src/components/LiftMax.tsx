import { trainingTexts } from "../texts/texts";

export interface LiftMaxProps {
  /** « 180 kg ». */
  max: string;
  /** « (3RM) », when it is estimated. */
  estimatedFrom?: string | undefined;
  /** It is an estimate, when nothing says from what. */
  estimated?: boolean;
}

/** « 1RM 180 kg », or « 1RM ≈ 121 kg (3RM) ». */
export function LiftMax({ max, estimatedFrom, estimated = Boolean(estimatedFrom) }: LiftMaxProps) {
  return (
    <p className="lift-max">
      {trainingTexts("Max")}{" "}
      {estimated && (
        <>
          <span aria-hidden="true">{"≈\u00a0"}</span>
          <span className="visually-hidden">{trainingTexts("Max.About")} </span>
        </>
      )}
      {max}
      {estimatedFrom && (
        <>
          {" "}
          <span>{estimatedFrom}</span>
        </>
      )}
    </p>
  );
}
