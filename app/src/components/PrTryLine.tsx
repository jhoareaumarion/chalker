import type { ReactNode } from "react";
import { ButtonRow } from "./ButtonRow";
import { LiftPictogram } from "./LiftPictogram";

export interface PrTryLineProps {
  /** « Back squat », and its page. */
  lift: string;
  href: string;
  /** PrTryCounts, or the record of a lift to test again. */
  children: ReactNode;
  /** « D’après 5 × 95 kg, For Time du 21 déc. ». */
  source: string;
  /** « Prévoir », then « Ignorer »: small buttons. */
  actions: ReactNode;
}

/** A record to attempt, or a lift to test again, in a list. */
export function PrTryLine({ lift, href, children, source, actions }: PrTryLineProps) {
  return (
    <li className="card stack-sm pr-try-line">
      <div className="row">
        <LiftPictogram lift={lift} />
        <span className="row-main">
          <a className="row-title" href={href}>
            {lift}
          </a>
          {children}
          <span className="muted small">{source}</span>
        </span>
      </div>
      <ButtonRow className="pr-try-actions">{actions}</ButtonRow>
    </li>
  );
}
