import type { ReactNode } from "react";
import { classes } from "./classes";

export interface ScoreProps {
  /** The number, already written: « 8:42 », « 97,5 ». */
  children: ReactNode;
  /** After it, smaller: « kg », « intervalles @ 60 kg ». */
  unit?: ReactNode;
  /** The smaller size, for a computed value. */
  small?: boolean;
}

/** A result, the largest text of its block. */
export function Score({ children, unit, small }: ScoreProps) {
  return (
    <p className={classes("score", small && "score-md")}>
      {children}
      {unit && (
        <>
          {" "}
          <span className="score-unit">{unit}</span>
        </>
      )}
    </p>
  );
}
