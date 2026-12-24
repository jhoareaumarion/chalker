import { open } from "../../navigation";
import type { StepsPart } from "../../rules/session-steps";
import { newStepsEntry, newStepsFilledEntry, type StepsEntry } from "../../rules/steps-flow";

/** Where the entry is; also a link, for one that begins empty. */
export const ENTRY = "/sessions/new/steps";
/** « Renfo libre »: the same pages, opened on a Renfo. */
export const RENFO_ENTRY = "/sessions/new/renfo";
const FILLED = "/sessions/new/filled";

let filled: StepsEntry | null = null;

/**
 * Opens the entry of a new session with its parts: it begins with the date and the score, then asks the RPE, and its
 * summary leads to each part. `title` is above the pages: « Benchmark · Fran · Rx ». When another entry waits, the
 * athlete chooses first between the two.
 */
export function openFilledEntry(parts: readonly StepsPart[], title: string) {
  filled = newStepsFilledEntry(parts, title);
  open(FILLED);
}

/** What the page of FILLED begins with; an empty entry when nothing was given, which leads to the draft. */
export const filledEntry = (): StepsEntry => filled ?? newStepsEntry(false);
