import type { ReactNode } from "react";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { BACK } from "../../navigation";
import { type StepsEntry, stepsIsFreeAlone } from "../../rules/steps-flow";
import { stepsEyebrow } from "../../rules/steps-text";
import { classText } from "../bookings/words";
import { words } from "./source";
import { useStep } from "./step";

export interface StepPageProps {
  title: string;
  eyebrow?: string;
  /** After the title: the figure of the movement. */
  picture?: ReactNode;
  children: ReactNode;
  /** The buttons of the bar. The main one has the type "submit": Enter presses it. */
  actions?: ReactNode;
  onSubmit?: () => void;
}

/** The class says enough above a page that is of no part in particular; the others still name theirs. */
const ofTheSession = (entry: StepsEntry) =>
  ["parts", "end", "rpe", "summary"].includes(entry.at.step) || stepsIsFreeAlone(entry);

/** One question of the entry: its title, its fields, and the bar with what leads on. */
export function StepPage({ title, eyebrow, picture, children, actions, onSubmit }: StepPageProps) {
  const { entry, eyebrow: own } = useStep();
  return (
    <form
      className="stack"
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        onSubmit?.();
      }}
    >
      <div className="stack-sm">
        {entry.booked && <p className="eyebrow">{classText(entry.booked)}</p>}
        {!(entry.booked && ofTheSession(entry)) && (
          <p className="eyebrow">{eyebrow ?? own ?? stepsEyebrow(entry, words)}</p>
        )}
        <BackTitle href={BACK} title={title}>
          {picture}
        </BackTitle>
      </div>
      {children}
      {actions && <ActionBar>{actions}</ActionBar>}
    </form>
  );
}
