import { classes } from "./classes";

export interface RunStepperProps {
  value: string;
  /** « reps par bras », « kg × 2 ». */
  unit: string;
  /** Not as planned. */
  changed: boolean;
  /** « Moins de reps, Back squat ». */
  less: string;
  more: string;
  onLess: () => void;
  onMore: () => void;
}

/** A number of the set being done, corrected with − and +. Several are side by side in a <div className="run-set">. */
export function RunStepper({ value, unit, changed, less, more, onLess, onMore }: RunStepperProps) {
  return (
    <div className={classes("run-stepper", changed && "changed")}>
      <button type="button" className="btn" aria-label={less} onClick={onLess}>
        {"−"}
      </button>
      <p>
        <strong>{value}</strong>
        <span>{unit}</span>
      </p>
      <button type="button" className="btn" aria-label={more} onClick={onMore}>
        {"+"}
      </button>
    </div>
  );
}
