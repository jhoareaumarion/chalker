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
  /** The page of the session it comes from. */
  sourceHref?: string;
  /** « Prévoir », then « Ignorer »: small buttons. */
  actions?: ReactNode;
}

/** A record to attempt, or a lift to test again, in a list. */
export function PrTryLine({ lift, href, children, source, sourceHref, actions }: PrTryLineProps) {
  return (
    <li className="card stack-sm pr-try-line">
      <div className="row">
        <LiftPictogram lift={lift} />
        <span className="row-main">
          <a className="row-title" href={href}>
            {lift}
          </a>
          {children}
          {sourceHref ? (
            <a className="muted small" href={sourceHref}>
              {source}
            </a>
          ) : (
            <span className="muted small">{source}</span>
          )}
        </span>
      </div>
      {actions && <ButtonRow className="pr-try-actions">{actions}</ButtonRow>}
    </li>
  );
}
