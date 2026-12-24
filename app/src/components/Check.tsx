import { type ReactNode, useId } from "react";
import { ErrorMessage } from "./ErrorMessage";
import { described } from "./Field";

export interface CheckProps {
  children: ReactNode;
  checked: boolean;
  onChange: (checked: boolean) => void;
  disabled?: boolean;
  /** What leaving it unticked means. */
  hint?: string | undefined;
  /** Why it was refused. */
  error?: string | undefined;
}

/** A box to tick, on a line that can be tapped as a whole. */
export function Check({ children, checked, onChange, disabled, hint, error }: CheckProps) {
  const id = useId();
  const box = (
    <label className="check">
      <input
        type="checkbox"
        checked={checked}
        onChange={(event) => onChange(event.target.checked)}
        disabled={disabled}
        {...described(id, hint, error)}
      />{" "}
      {children}
    </label>
  );
  if (!hint && !error) return box;
  return (
    <div>
      {box}
      {hint && (
        <p className="hint" id={`${id}-hint`}>
          {hint}
        </p>
      )}
      {error && <ErrorMessage id={`${id}-error`}>{error}</ErrorMessage>}
    </div>
  );
}
