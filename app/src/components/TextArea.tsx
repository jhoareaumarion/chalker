import type { Ref } from "react";
import { classes } from "./classes";
import { Field, type FieldProps } from "./Field";

export interface TextAreaProps extends FieldProps {
  value: string;
  /** Not given for a text to read or to copy. */
  onChange?: (value: string) => void;
  readOnly?: boolean;
  /** 5 lines when nothing is given; a note takes 2. */
  rows?: number;
  maxLength?: number;
  disabled?: boolean;
  ref?: Ref<HTMLTextAreaElement>;
}

/** Several lines of text. */
export function TextArea({ value, onChange, rows = 5, maxLength, disabled, readOnly, ref, ...field }: TextAreaProps) {
  return (
    <Field {...field}>
      {(control) => (
        <textarea
          {...control}
          ref={ref}
          className={classes("textarea", rows < 5 && "textarea-sm")}
          rows={rows}
          value={value}
          onChange={(event) => onChange?.(event.target.value)}
          readOnly={readOnly}
          maxLength={maxLength}
          disabled={disabled}
        />
      )}
    </Field>
  );
}
