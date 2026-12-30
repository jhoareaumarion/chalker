import type { ComponentProps } from "react";
import { classes } from "./classes";

export interface NumberInputProps
  extends Pick<
    ComponentProps<"input">,
    | "id"
    | "aria-label"
    | "aria-describedby"
    | "aria-invalid"
    | "placeholder"
    | "disabled"
    | "onFocus"
    | "onBlur"
    | "ref"
  > {
  /** As it is typed: « 97,5 ». The screen checks it. */
  value: string;
  onChange: (value: string) => void;
  /** Opens the keyboard that has a comma. */
  decimal?: boolean | undefined;
  /** Its width in characters; that of its container when nothing is given. */
  width?: 4 | 6 | undefined;
  maxLength?: number | undefined;
  className?: string;
}

/** The input of a number alone, centred. With a label, NumberField. */
export function NumberInput({ value, onChange, decimal, width, className, ...input }: NumberInputProps) {
  return (
    <input
      {...input}
      className={classes("input input-num", width && `input-w${width}`, className)}
      type="text"
      inputMode={decimal ? "decimal" : "numeric"}
      value={value}
      onChange={(event) => onChange(event.target.value)}
      autoComplete="off"
    />
  );
}
