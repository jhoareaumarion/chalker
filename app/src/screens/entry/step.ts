import { createContext, type ReactNode, useContext } from "react";
import type { SessionError } from "../../rules/session-input";
import type { StepsPart } from "../../rules/session-steps";
import type { StepsEntry, StepsField, StepsPlace } from "../../rules/steps-flow";
import { stepsErrorKey } from "../../rules/steps-text";
import { type EntrySource, texts } from "./source";

/** What is wrong on the page shown, and the field that says it. */
export interface StepError {
  readonly field: StepsField;
  readonly message: string;
  /** The movement whose number is wrong, in the last round of an AMRAP. */
  readonly line?: number | null;
}

/** What a page of the entry has and can do. A page is a component without properties, listed in steps.ts. */
export interface Step {
  readonly entry: StepsEntry;
  readonly at: StepsPlace;
  readonly source: EntrySource;
  /** The date is to come: it is a plan, with neither score nor RPE. */
  readonly ahead: boolean;
  /** The date of the session, "2026-12-24T18:30": the one chosen, or the time the entry was opened. */
  readonly performed: string;
  readonly error: StepError | null;
  /** The session is being saved. */
  readonly saving: boolean;
  /** Something changed on this page; it is kept at once. */
  readonly change: (change: (entry: StepsEntry) => StepsEntry) => void;
  readonly fail: (error: StepError | null) => void;
  /** To another page, back coming to this one. `entry`: with what this page changed. */
  readonly go: (to: StepsPlace, entry?: StepsEntry) => void;
  /** « Continuer », once the page is checked. */
  readonly next: (entry?: StepsEntry) => void;
  /** Begins again with this entry: nothing to go back to. */
  readonly restart: (entry: StepsEntry) => void;
  readonly save: () => void;
  /** The line above the title, when the entry is not that of a new session. */
  readonly eyebrow?: string;
  /** For a session that was proposed. */
  readonly proposal?: {
    /** Something is no longer as it was proposed. */
    readonly changed: boolean;
    /** Takes its draft away: another proposal is asked for. */
    readonly forget: () => Promise<void>;
  };
  /** What the page of the date and the scores says when a session is being corrected. */
  readonly end?: {
    readonly title: (dateOnly: boolean) => string;
    /** Under the date: only a plan can be given a date to come. */
    readonly hint: boolean;
    readonly after: ReactNode;
    readonly submit: string;
  };
}

export const StepContext = createContext<Step | null>(null);

export function useStep(): Step {
  const step = useContext(StepContext);
  if (!step) throw new Error("A page of the entry is out of the entry");
  return step;
}

/** The part this page asks about. */
export function usePart(): StepsPart {
  const { entry, at } = useStep();
  const part = entry.parts[at.part];
  if (!part) throw new Error("The part is gone");
  return part;
}

/** The message of a field, for the page to show; undefined for none. */
export const errorOf = ({ error }: Step, field: StepsField) => (error?.field === field ? error.message : undefined);

/** What is wrong, in the words of the site; the errors with slots have words of their own. */
export const errorText = (code: SessionError, ...slots: string[]) => texts(stepsErrorKey(code), ...slots);
