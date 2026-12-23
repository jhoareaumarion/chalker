import { type ReactNode, useId } from "react";
import { componentTexts } from "../texts/texts";
import { ErrorMessage } from "./ErrorMessage";

export interface FieldProps {
  label: ReactNode;
  /** Adds « (facultatif) » after the label. */
  optional?: boolean | undefined;
  /** What to know before filling it. */
  hint?: ReactNode;
  /** Why it was refused. */
  error?: string | undefined;
}

/** What ties a control to its label, its hint and its error. */
export interface ControlProps {
  id: string;
  "aria-describedby": string | undefined;
  "aria-invalid": true | undefined;
}

export interface FieldBlockProps extends FieldProps {
  /** Draws the control, which takes the attributes it is given. */
  children: (control: ControlProps) => ReactNode;
}

/** A control with its label, its hint and its error. The fields below are made of it; use it for another control. */
export function Field({ label, optional, hint, error, children }: FieldBlockProps) {
  const id = useId();
  return (
    <div className="field">
      <label htmlFor={id}>
        {label}
        {optional && <OptionalMark />}
      </label>
      {children({ id, ...described(id, hint, error) })}
      {hint && (
        <p className="hint" id={`${id}-hint`}>
          {hint}
        </p>
      )}
      {error && <ErrorMessage id={`${id}-error`}>{error}</ErrorMessage>}
    </div>
  );
}

export function described(id: string, hint: ReactNode, error: string | undefined) {
  const ids = [hint && `${id}-hint`, error && `${id}-error`].filter(Boolean).join(" ");
  return { "aria-describedby": ids || undefined, "aria-invalid": error ? (true as const) : undefined };
}

/** « (facultatif) », after a label. */
export function OptionalMark() {
  return (
    <>
      {" "}
      <span className="optional">{componentTexts("Optional")}</span>
    </>
  );
}
