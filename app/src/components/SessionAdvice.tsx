import { type ReactNode, useState } from "react";
import { trainingTexts } from "../texts/texts";
import { Icon } from "./Icon";

export interface SessionAdviceProps {
  /** « Séance allégée ». */
  title: string;
  /** « VFC basse sur 7 nuits ». */
  reason?: string;
  /** « Polar ». */
  source?: string;
  /** It asks for a lighter session: an arrow down, and it is open from the start. */
  lighter?: boolean;
  /** AdviceFinding elements under their titles, then what changes. */
  children: ReactNode;
}

/** « Avant ta séance »: what the nights say, and what to do; folded when there is nothing to change. */
export function SessionAdvice({ title, reason, source, lighter = false, children }: SessionAdviceProps) {
  const [open, setOpen] = useState(lighter);
  return (
    <details className="card prep-fold" open={open} onToggle={(event) => setOpen(event.currentTarget.open)}>
      <summary>
        <Icon name={lighter ? "i-down" : "i-check"} {...(lighter && { className: "prep-sum-down" })} />
        <span className="prep-sum">
          <span className="part-kind">{trainingTexts("Advice")}</span>
          <span className="prep-title">{title}</span>
          {reason && <span className="prep-reason">{reason}</span>}
          {source && <span className="muted small data-source">{source}</span>}
        </span>
        <Icon name="i-chevron" />
      </summary>
      <div className="stack-sm">{children}</div>
    </details>
  );
}
