import { DurationWheel } from "../../../components/DurationWheel";
import { SegmentedChoice } from "../../../components/SegmentedChoice";
import { partTextDuration } from "../../../rules/part-text";
import { texts } from "../source";

export interface DurationProps {
  label: string;
  minutesName?: string;
  secondsName?: string;
  /** In seconds, as all that follows. */
  value: number;
  onChange: (seconds: number) => void;
  /** Those offered in one tap. */
  usual: readonly number[];
  least: number;
  most: number;
  /** Whole minutes, or minutes and seconds. */
  whole?: boolean;
}

/** A duration: the usual ones in one tap, and the wheel for any other, both on the same value. */
export function Duration({
  label,
  minutesName,
  secondsName,
  value,
  onChange,
  usual,
  least,
  most,
  whole,
}: DurationProps) {
  return (
    <div className="stack-sm">
      <SegmentedChoice
        label={label}
        look={whole ? "tiles" : "tiles-4"}
        options={usual.map((each) => ({
          value: String(each),
          text: whole ? String(each / 60) : partTextDuration(each),
        }))}
        value={usual.includes(value) ? String(value) : null}
        onChange={(chosen) => onChange(Number(chosen))}
      />
      <DurationWheel
        name={label}
        minutesName={minutesName ?? texts("Steps.Duration.Minutes")}
        {...(!whole && { secondsName: secondsName ?? texts("Steps.Duration.Seconds") })}
        value={value}
        onChange={onChange}
        least={least}
        most={most}
      />
    </div>
  );
}
