import { type ReactNode, useId } from "react";
import { classes } from "./classes";
import { ErrorMessage } from "./ErrorMessage";
import { described, type FieldProps, OptionalMark } from "./Field";
import { type Gap, gapClass } from "./gap";

export interface FieldGroupProps extends FieldProps {
  children: ReactNode;
  gap?: Gap;
}

/** Several controls that answer one question, named together. */
export function FieldGroup({ label, optional, hint, error, gap, children }: FieldGroupProps) {
  const id = useId();
  return (
    <fieldset
      className={classes("field", gapClass(gap))}
      aria-describedby={described(id, hint, error)["aria-describedby"]}
    >
      <legend className="label">
        {label}
        {optional && <OptionalMark />}
      </legend>
      {children}
      {hint && (
        <p className="hint" id={`${id}-hint`}>
          {hint}
        </p>
      )}
      {error && <ErrorMessage id={`${id}-error`}>{error}</ErrorMessage>}
    </fieldset>
  );
}
