import { Field, type FieldProps } from "./Field";

export interface DateFieldProps extends FieldProps {
  /** A day, « 2026-12-04 », as `min` and `max`; empty when none is chosen. */
  value: string;
  onChange: (value: string) => void;
  min?: string;
  max?: string;
}

/** A day, chosen in the calendar of the phone. */
export function DateField({ value, onChange, min, max, ...field }: DateFieldProps) {
  return (
    <Field {...field}>
      {(control) => (
        <input
          {...control}
          className="input"
          type="date"
          value={value}
          onChange={(event) => onChange(event.target.value)}
          min={min}
          max={max}
        />
      )}
    </Field>
  );
}
