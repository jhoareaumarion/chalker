import type { ReactNode } from "react";
import { classes } from "./classes";
import { Icon } from "./Icon";

export interface AdviceFindingProps {
  measure: "nights" | "sleep";
  /** « Ta VFC est sous tes valeurs ». */
  title: string;
  /** It weighs in the advice. */
  drives?: boolean;
  /** « 54 ms sur 7 nuits, −8 % », « habituel 56–62 ms ». */
  facts: readonly string[];
  /** Its chart. */
  children?: ReactNode;
}

/** What one measure of the nights says: an item of a <ul className="prep-findings"> in SessionAdvice. */
export function AdviceFinding({ measure, title, drives, facts, children }: AdviceFindingProps) {
  return (
    <li
      className={classes("prep-finding", measure === "nights" ? "prep-c-hrv" : "prep-c-sleep", drives && "prep-drives")}
    >
      <p className="prep-finding-head">
        <Icon
          name={drives ? "i-down" : "i-check"}
          className={drives ? "prep-mark prep-mark-down" : "prep-mark prep-mark-ok"}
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
