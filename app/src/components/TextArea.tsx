import { classes } from "./classes";
import { Field, type FieldProps } from "./Field";

export interface TextAreaProps extends FieldProps {
  value: string;
  onChange: (value: string) => void;
  /** 5 lines when nothing is given; a note takes 2. */
  rows?: number;
  maxLength?: number;
  disabled?: boolean;
}

/** Several lines of text. */
export function TextArea({ value, onChange, rows = 5, maxLength, disabled, ...field }: TextAreaProps) {
  return (
    <Field {...field}>
      {(control) => (
        <textarea
          {...control}
          className={classes("textarea", rows < 5 && "textarea-sm")}
          rows={rows}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          maxLength={maxLength}
          disabled={disabled}
        />
      )}
    </Field>
  );
}
