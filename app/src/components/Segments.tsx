import { useId } from "react";
import { classes } from "./classes";

export interface Segment<Value extends string> {
  value: Value;
  text: string;
  disabled?: boolean;
}

export interface SegmentsProps<Value extends string> {
  options: readonly Segment<Value>[];
  /** Null when none is chosen. */
  value: Value | null;
  onChange: (value: Value) => void;
  /** The group's name, when no FieldGroup around it says it. */
  name?: string;
  /** "values": loads or durations, as many on a line as fit. "tiles": five on a line. "tiles-4": four. "round": smaller. */
  look?: "values" | "tiles" | "tiles-4" | "round";
}

const looks = {
  values: "seg-values",
  tiles: "seg-values duration-tiles",
  "tiles-4": "seg-values duration-tiles duration-tiles-4",
  round: "seg-round",
};

/** A few choices side by side, one at a time. With a label, SegmentedChoice. */
export function Segments<Value extends string>({ options, value, onChange, name, look }: SegmentsProps<Value>) {
  const id = useId();
  return (
    // biome-ignore lint/a11y/useAriaPropsSupportedByRole: with a name, it has the role of a group.
    <div className={classes("seg", look && looks[look])} role={name && "radiogroup"} aria-label={name}>
      {options.map((option) => (
        <div key={option.value} className="seg-item">
          <input
            type="radio"
            id={`${id}-${option.value}`}
            name={id}
            value={option.value}
            checked={option.value === value}
            onChange={() => onChange(option.value)}
            disabled={option.disabled}
          />
          <label htmlFor={`${id}-${option.value}`}>{option.text}</label>
        </div>
      ))}
    </div>
  );
}
