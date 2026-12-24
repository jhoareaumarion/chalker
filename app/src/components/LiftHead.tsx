import { FigurePictogram } from "./FigurePictogram";
import { LiftMax } from "./LiftMax";

export interface LiftHeadProps {
  /** « Back squat ». */
  lift: string;
  /** Its 1RM, already written: « 180 kg ». */
  max?: string | undefined;
  /** Where the 1RM comes from when it is estimated: « (3RM) ». */
  estimatedFrom?: string | undefined;
}

/** A lift above its sets, with the 1RM they are compared with. */
export function LiftHead({ lift, max, estimatedFrom }: LiftHeadProps) {
  return (
    <div className="lift-head">
      <FigurePictogram movement={lift} />
      <h4 className="lift-name">{lift}</h4>
      {max && <LiftMax max={max} estimatedFrom={estimatedFrom} />}
    </div>
  );
}
