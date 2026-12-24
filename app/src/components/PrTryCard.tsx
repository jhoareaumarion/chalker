import { type ReactNode, useId } from "react";
import { trainingTexts } from "../texts/texts";
import { ButtonRow } from "./ButtonRow";
import { Icon } from "./Icon";
import { MaxTag } from "./MaxTag";

export interface PrTryCardProps {
  /** « 110 kg ». */
  estimate: string;
  /** « possible en 1RM ». */
  possible: string;
  /** Where it comes from, with the link to that session. */
  children: ReactNode;
  /** « Prévoir une séance PR », then « Ignorer »: small buttons. */
  actions?: ReactNode;
}

/** The record to attempt, on the page of its lift. */
export function PrTryCard({ estimate, possible, children, actions }: PrTryCardProps) {
  const id = useId();
  return (
    <section className="card stack-sm pr-try" aria-labelledby={id}>
      <h2 className="eyebrow" id={id}>
        <Icon name="i-target" small /> {trainingTexts("Try.Title")}
      </h2>
      <p className="num">
        <MaxTag from="estimate" load={estimate} /> <strong>{possible}</strong>
      </p>
      <p className="small muted">{children}</p>
      {actions && <ButtonRow className="pr-try-actions">{actions}</ButtonRow>}
    </section>
  );
}
