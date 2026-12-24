import { Field, type FieldProps } from "./Field";

export interface DateTimeFieldProps extends FieldProps {
  /** « 2026-12-04T18:30 », in the time zone of the phone; empty when none is chosen. */
  value: string;
  onChange: (value: string) => void;
}

/** A day and a time, chosen in the calendar and the clock of the phone. For a day alone, DateField. */
export function DateTimeField({ value, onChange, ...field }: DateTimeFieldProps) {
  return (
    <Field {...field}>
      {(control) => (
        <input
          {...control}
          className="input"
          type="datetime-local"
          value={value}
          onChange={(event) => onChange(event.target.value)}
        />
      )}
    </Field>
  );
}
