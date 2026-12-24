import type { Movements } from "./movement";
import type { Session, SessionPart } from "./session";
import { newPartForm, type PartForm, partFormFrom } from "./session-form";
import { type StepsPart, type StepsSource, sessionStepsOf } from "./session-steps";
import { stepsIsScored, stepsPartForm } from "./steps-rules";

// wwwroot/assets/steps-edit.js, what a correction sends: a part that was not touched goes back as it was read, one
// whose score alone changed goes back with its movements as read, and only a part reshaped is read from the pages.

/** A part as it was read, kept with it: the `key` and the `fields` of the site. */
export interface StepsOrigin {
  /** The id of the part of the session. */
  readonly id: string;
  /** What the pages gave of it, but its score, then its score. */
  readonly shape: string;
  readonly score: string;
  /** Its form, which holds what the pages cannot: a Force part done several times, a height off its list. */
  readonly form: PartForm;
}

/** A part of an entry that corrects a session; without `origin`, it was added. */
export type StepsCorrected = StepsPart & { readonly origin?: StepsOrigin };

/** The fields of the score in a form (`SCORE` of steps-edit.js). */
const SCORE = [
  "totalReps",
  "outcome",
  "repsMissing",
  "repsAtCap",
  "timeMin",
  "timeSec",
  "rounds",
  "extraReps",
  "lastRoundState",
  "lastRound",
] as const;

const markOf = ({ benchmarkKey, benchmarkVersion }: PartForm) => ({ benchmarkKey, benchmarkVersion });

/**
 * `form`, with the benchmark mark that the saved part has now: the page of the session sets and removes it, so that one
 * made since the part was read stays. Not when the form is no longer of the same type, or has a mark of its own.
 */
function withMarkSaved(form: PartForm, read: PartForm, saved: PartForm | null): PartForm {
  const unchanged = JSON.stringify(markOf(form)) === JSON.stringify(markOf(read));
  return saved && unchanged && saved.type === form.type ? { ...form, ...markOf(saved) } : form;
}

const scoreOf = (form: PartForm) => Object.fromEntries(SCORE.map((name) => [name, form[name]]));

function keyOf(part: StepsPart) {
  const form = stepsPartForm(part, false);
  const score = scoreOf(form);
  return { shape: JSON.stringify({ ...form, ...scoreOf(newPartForm()) }), score: JSON.stringify(score) };
}

/** What the pages give of a part but its score, to tell whether it was changed. */
export const stepsShapeOf = (part: StepsPart): string => keyOf(part).shape;

/** The parts of a session to correct; null when one of its movements is no longer in the athlete's catalogue. */
export function stepsCorrectionOf(
  session: Session,
  movements: Movements,
  source: StepsSource,
): readonly StepsCorrected[] | null {
  const parts = sessionStepsOf(session, source);
  const saved = session.parts.toSorted((a, b) => a.position - b.position);
  return (
    parts?.map((part, at) => {
      const read = saved[at] as SessionPart;
      return { ...part, origin: { id: read.id, ...keyOf(part), form: partFormFrom(read, movements) } };
    }) ?? null
  );
}

/** What the pages would send differently: the part is « Modifiée » on its card. */
export const stepsCorrectionIsReshaped = (part: StepsCorrected) =>
  part.origin !== undefined && keyOf(part).shape !== part.origin.shape;

/** Its score is not the one read. */
export const stepsCorrectionIsRescored = (part: StepsCorrected) =>
  part.origin !== undefined && keyOf(part).score !== part.origin.score;

/**
 * The forms to save, and for each the part of `session` that stays as it is, else null. `session` is the one saved
 * now. `ahead`: it stays a plan, without score. `validating`: a plan is being done, so its scores are what the pages say.
 */
export function stepsCorrectionForms(
  parts: readonly StepsCorrected[],
  session: Session,
  movements: Movements,
  ahead: boolean,
  validating: boolean,
): { readonly forms: readonly PartForm[]; readonly kept: readonly (SessionPart | null)[] } {
  const each = parts.map((part) => {
    const { origin } = part;
    if (!origin) return { form: stepsPartForm(part, ahead), kept: null };
    const read = session.parts.find(({ id }) => id === origin.id);
    const now = read ? partFormFrom(read, movements) : null;
    const marked = (form: PartForm) => withMarkSaved(form, origin.form, now);
    if (stepsCorrectionIsReshaped(part)) return { form: marked(stepsPartForm(part, ahead)), kept: null };
    if ((validating && stepsIsScored(part)) || stepsCorrectionIsRescored(part)) {
      return { form: marked({ ...origin.form, ...scoreOf(stepsPartForm(part, ahead)) } as PartForm), kept: null };
    }
    // Changed elsewhere since it was read, the part saved is no longer the one that was shown: its form says what it was.
    const form = marked(origin.form);
    return { form, kept: read && JSON.stringify(now) === JSON.stringify(form) ? read : null };
  });
  return { forms: each.map(({ form }) => form), kept: each.map(({ kept }) => kept) };
}
