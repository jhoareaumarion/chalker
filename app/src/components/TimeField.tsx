import { useLayoutEffect, useRef } from "react";
import { Field, type FieldProps } from "./Field";
import { carried, timeOfDigits } from "./typedTime";

export interface TimeFieldProps extends FieldProps {
  /** « 13:42 », or empty. */
  value: string;
  onChange: (value: string) => void;
}

/** The time of a result, typed as digits: 1342 for 13:42. For a duration to choose, DurationWheel. */
export function TimeField({ value, onChange, ...field }: TimeFieldProps) {
  const input = useRef<HTMLInputElement>(null);
  // The colon moves as digits come: the caret stays after the last one.
  useLayoutEffect(() => {
    if (document.activeElement === input.current) input.current?.setSelectionRange(value.length, value.length);
  }, [value]);
  return (
    <Field {...field}>
      {(control) => (
        <input
          {...control}
          ref={input}
          className="input input-num input-time"
          type="text"
          inputMode="numeric"
          placeholder="0:00"
          maxLength={6}
          autoComplete="off"
          value={value}
          onChange={(event) => onChange(timeOfDigits(event.target.value))}
          onBlur={() => {
            const time = carried(value);
            if (time !== value) onChange(time);
          }}
        />
      )}
    </Field>
  );
}
