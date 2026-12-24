import type { ReactNode } from "react";
import { ActionBar } from "../../components/ActionBar";
import { BackTitle } from "../../components/BackTitle";
import { BACK } from "../../navigation";
import { stepsEyebrow } from "../../rules/steps-text";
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
        <p className="eyebrow">{eyebrow ?? own ?? stepsEyebrow(entry, words)}</p>
        <BackTitle href={BACK} title={title}>
          {picture}
        </BackTitle>
      </div>
      {children}
      {actions && <ActionBar>{actions}</ActionBar>}
    </form>
  );
}
