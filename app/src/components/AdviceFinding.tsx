import type { ReactNode } from "react";
import { classes } from "./classes";
import { Icon } from "./Icon";

export interface AdviceFindingProps {
  /** The measure of the nights whose colour it takes; left out for a finding of « À savoir », with an i. */
  measure?: "nights" | "sleep";
  /** « Ta VFC est sous tes valeurs ». */
  title: string;
  /** It weighs in the advice. */
  drives?: boolean;
  /** A measure out of its usual values: without weighing in the advice, an i and no colour, never a check. */
  unusual?: boolean;
  /** « 54 ms sur 7 nuits, −8 % », « habituel 56–62 ms ». */
  facts: readonly string[];
  /** Its chart. */
  children?: ReactNode;
}

/** One thing said before a session: an item of a <ul className="prep-findings"> in SessionAdvice. */
export function AdviceFinding({ measure, title, drives, unusual, facts, children }: AdviceFindingProps) {
  const sign = measure && drives ? "down" : measure && !unusual ? "ok" : null;
  return (
    <li
      className={classes(
        "prep-finding",
        measure && (measure === "nights" ? "prep-c-hrv" : "prep-c-sleep"),
        drives && "prep-drives",
      )}
    >
      <p className="prep-finding-head">
        <Icon
          name={sign === "down" ? "i-down" : sign === "ok" ? "i-check" : "i-info"}
          className={sign ? `prep-mark prep-mark-${sign}` : "prep-mark"}
        />
        <strong>{title}</strong>
      </p>
      <p className="prep-facts">
        {facts.map((fact) => (
          <span key={fact} className="prep-facts-line">
            {fact}
          </span>
        ))}
      </p>
      {children}
    </li>
  );
}
