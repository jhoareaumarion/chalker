import type { ReactNode } from "react";
import { classes } from "./classes";

export interface ComputedProps {
  label: ReactNode;
  /** The result, already written: « 10:00 ». */
  children: ReactNode;
  /** In the text of the line, not in the display face. */
  plain?: boolean;
}

/** What the fields around it give; read again by a screen reader when it changes. */
export function Computed({ label, children, plain }: ComputedProps) {
  return (
    <p className="computed">
      <span>{label}</span> <output className={classes(plain ? "num" : "score score-md")}>{children}</output>
    </p>
  );
}
