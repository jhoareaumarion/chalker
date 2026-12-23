import { type ReactNode, useId } from "react";
import type { FieldProps } from "./Field";
import { FieldGroup } from "./FieldGroup";

export interface RadioListProps<Value extends string> extends FieldProps {
  options: readonly {
    value: Value;
    text: ReactNode;
    /** What it means, under the text. */
    note?: string;
  }[];
  /** Null when none is chosen. */
  value: Value | null;
  onChange: (value: Value) => void;
}

/** A question whose answers are sentences, one per line. */
export function RadioList<Value extends string>({ options, value, onChange, ...field }: RadioListProps<Value>) {
  const name = useId();
  return (
    <FieldGroup {...field} gap="sm">
      {options.map((option) => (
        <label key={option.value} className="check">
          <input type="radio" name={name} checked={option.value === value} onChange={() => onChange(option.value)} />{" "}
          {option.note ? (
            <span>
              {option.text}
              <br />
              <span className="muted small sensor-hint">{option.note}</span>
            </span>
          ) : (
            option.text
          )}
        </label>
      ))}
    </FieldGroup>
  );
}
