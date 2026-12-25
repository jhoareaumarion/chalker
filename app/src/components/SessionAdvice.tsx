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
  /** It concludes nothing, without the nights: an i in place of the check. */
  unconcluded?: boolean;
  /** Open from the start though the session is not to be lighter: it has something to know. */
  open?: boolean;
  /** AdviceFinding elements under their titles, then what changes. */
  children: ReactNode;
}

/** « Avant ta séance »: what the nights say, what to do and what to know; folded when there is nothing of them. */
export function SessionAdvice({
  title,
  reason,
  source,
  lighter = false,
  unconcluded = false,
  open: told = false,
  children,
}: SessionAdviceProps) {
  const [open, setOpen] = useState(lighter || told);
  return (
    <details className="card prep-fold" open={open} onToggle={(event) => setOpen(event.currentTarget.open)}>
      <summary>
        <Icon
          name={lighter ? "i-down" : unconcluded ? "i-info" : "i-check"}
          {...((lighter || unconcluded) && { className: "prep-sum-down" })}
        />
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
