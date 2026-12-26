import { type BookedClass, sameClass } from "./bookings";
import type { Day } from "./days";
import type { PlanSummary } from "./plan-proposal";
import type { PartType } from "./session";
import type { SessionError } from "./session-input";
import type { StepsBlock, StepsLine, StepsPart, StepsSetLine } from "./session-steps";
import {
  newStepsFreeRenfo,
  newStepsPart,
  stepsInBlocks,
  stepsInTurn,
  stepsIsCapped,
  stepsIsScored,
  stepsIsStarted,
  stepsOnlyRests,
  stepsProblemOf,
  stepsUnitOf,
  stepsWithoutEmptyBlocks,
} from "./steps-rules";

// wwwroot/assets/steps.js, the order of its pages: which one comes next, which one back leads to, and where a field that
// was refused is. A new session only: what steps-edit.js adds to correct one is not here, but the page of one part, which
// a proposed session has too.

export const STEPS = [
  "type",
  "part",
  "time",
  "rest",
  "text",
  "buyIn",
  "round",
  "moves",
  "figures",
  "sets",
  "lift",
  "series",
  "parts",
  "end",
  "rpe",
  "summary",
] as const;

/** One question of the entry. */
export type StepsStep = (typeof STEPS)[number];

/** A page of the entry, and what it is about. */
export interface StepsPlace {
  readonly step: StepsStep;
  /** The part it asks about; the next one for the type of a part to add. */
  readonly part: number;
  /** The movements are those of the buy-in, not of a round. */
  readonly buyIn?: boolean | undefined;
  /** The block of a For Time or a Renfo, or the lift of a Force part. */
  readonly block?: number | undefined;
  /** The movement, or the sets, being changed. */
  readonly line?: number | undefined;
  /** The movement being added: its id, or « new:Sandbag carry » for one the catalogue lacks. */
  readonly movement?: string | undefined;
  /** The movement being added is a rest. */
  readonly rest?: boolean | undefined;
  /** It was opened from the list it completes, and goes back to it. */
  readonly back?: boolean | undefined;
  /** The page a part is being corrected from: where its last page leads. */
  readonly from?: "parts" | "summary" | "end" | undefined;
}

/** What a proposed session was made from: it is kept with the plan, and another movement is drawn from it. */
export interface StepsProposal {
  /** The keys of the skills it is for, in the order of the tree; none when it is for lifts. */
  readonly skills: readonly string[];
  /** The type of work of each skill. */
  readonly types: Readonly<Record<string, string>>;
  /** The ids of the lifts of a proposed Renfo; a saved plan keeps them. */
  readonly lifts: readonly string[];
  /** The lifts of a PR session and the rep count attempted on each; a saved plan keeps nothing of them. */
  readonly picks?: readonly { readonly movementId: string; readonly reps: number }[];
  readonly area: string | null;
  /** The day it was made: its date and its loads are not those of another day. */
  readonly day: Day;
  /** The estimate of the proposal as made, not of what was changed since. */
  readonly summary: PlanSummary;
}

/** What is being entered, whole: it is kept as it is until the session is saved. */
export interface StepsEntry {
  /** « Renfo libre » is the same pages, opened on a Renfo. */
  readonly renfo: boolean;
  /** « Benchmark · Fran · Rx » for an entry opened with its parts; else null. */
  readonly title: string | null;
  /** What it was made of, the id of the session that is done again: another one is another entry. Null for none. */
  readonly origin: string | null;
  /** It opens on its summary, which asks the score and the RPE before it saves, and not on its date and its score. */
  readonly onSummary: boolean;
  /** On the summary, what it was made of: « Copie de ta séance du… ». */
  readonly said: string | null;
  /** The score and the RPE were asked: the summary saves. */
  readonly asked: boolean;
  readonly parts: readonly StepsPart[];
  /** "2026-12-24T18:30", as chosen; null while the date is left as it was given. */
  readonly date: string | null;
  readonly rpe: number | null;
  readonly notes: string;
  readonly at: StepsPlace;
  /** The movement or the sets being typed, kept in the part once their page is left by its button. */
  readonly typed: { readonly at: StepsPlace; readonly line: StepsLine | StepsSetLine } | null;
  /** For a session that was proposed: it is a plan, whatever its time. */
  readonly proposal: StepsProposal | null;
  /** The class booked in Peppy that it is for: its date is that of the class, and is not asked (ADR 0072). */
  readonly booked: BookedClass | null;
}

/** An entry just opened: the type of its first part, or the movements of « Renfo libre ». */
export const newStepsEntry = (renfo: boolean): StepsEntry => ({
  renfo,
  title: null,
  origin: null,
  onSummary: false,
  said: null,
  asked: false,
  parts: renfo ? [newStepsFreeRenfo()] : [],
  date: null,
  rpe: null,
  notes: "",
  at: { step: renfo ? "round" : "type", part: 0 },
  typed: null,
  proposal: null,
  booked: null,
});

/**
 * An entry for a class booked in Peppy, at its day and time. One that begins on its date and its score begins on what is
 * left to ask; `ahead`: the class is to come.
 */
export function stepsForClass(entry: StepsEntry, { name, day, startsAt, endsAt }: BookedClass, ahead: boolean) {
  const booked = { name, day, startsAt, endsAt };
  const given: StepsEntry = { ...entry, booked, date: `${day}T${startsAt.slice(0, 5)}` };
  return entry.at.step === "end" ? { ...given, at: afterParts(given, ahead) } : given;
}

/** Whether the date is still that of its class. */
export const stepsIsAtClass = ({ booked, date }: StepsEntry) =>
  booked !== null && date === `${booked.day}T${booked.startsAt.slice(0, 5)}`;

/** The page of the date and the score has nothing to ask: the date is that of a class, and there is no score to give. */
const skipsEnd = ({ booked, parts }: StepsEntry, ahead: boolean) =>
  booked !== null && (ahead || !parts.some(stepsIsScored));

/** The page after the last part. */
const afterParts = (entry: StepsEntry, ahead: boolean): StepsPlace => ({
  step: skipsEnd(entry, ahead) ? (ahead ? "summary" : "rpe") : "end",
  part: 0,
});

/** An entry opened with its parts, on its date and its score: a benchmark. */
export const newStepsFilledEntry = (parts: readonly StepsPart[], title: string): StepsEntry => ({
  ...newStepsEntry(false),
  title,
  parts,
  at: { step: "end", part: 0 },
});

/** An entry opened with its parts, on its summary: a session that is done again, or one that was proposed. */
export const newStepsSummaryEntry = (
  parts: readonly StepsPart[],
  title: string,
  { origin, said, date }: Pick<StepsEntry, "origin" | "said" | "date">,
): StepsEntry => ({
  ...newStepsFilledEntry(parts, title),
  origin,
  said,
  date,
  onSummary: true,
  at: { step: "summary", part: 0 },
});

/** A session that Chalker proposes, on its summary: `origin` tells one proposal from another. */
export const newStepsProposalEntry = (
  parts: readonly StepsPart[],
  title: string,
  origin: string,
  proposal: StepsProposal,
): StepsEntry => ({ ...newStepsSummaryEntry(parts, title, { origin, said: null, date: null }), proposal });

/** A draft of a proposal made on an earlier day is not taken up again. */
export const stepsEntryIsPast = ({ proposal }: StepsEntry, today: Day) => proposal !== null && proposal.day !== today;

const enteredOf = ({ parts, date, notes, typed }: StepsEntry) => JSON.stringify({ parts, date, notes, typed });

/** Whether the athlete changed something of the proposal: one that was only looked at leaves no draft. */
export const stepsEntryIsChanged = (entry: StepsEntry, asked: StepsEntry) => enteredOf(entry) !== enteredOf(asked);

/** Whether a draft goes on with what is asked for: the same kind of entry, made of the same thing, for the same class. */
export const stepsEntryIsSame = (draft: StepsEntry, asked: StepsEntry) =>
  draft.renfo === asked.renfo &&
  draft.title === asked.title &&
  draft.origin === asked.origin &&
  (draft.booked && asked.booked ? sameClass(draft.booked, asked.booked) : draft.booked === asked.booked);

/** The summary leads to the score and the RPE before it saves; a session to come has neither. */
export const stepsAsksFirst = ({ onSummary, asked }: StepsEntry, ahead: boolean) => onSummary && !asked && !ahead;

/** Whether there is anything to keep of it. */
export const stepsEntryIsStarted = ({ renfo, parts }: StepsEntry) =>
  renfo ? parts.some(stepsIsStarted) : parts.length > 0;

/** The part whose type is chosen at this place; the one that is there stays when it has this type. */
export function stepsWithType(entry: StepsEntry, place: number, type: PartType): StepsEntry {
  if (entry.parts[place]?.type === type) return entry;
  const part = entry.renfo && type === "accessory" ? newStepsFreeRenfo() : newStepsPart(type);
  return { ...entry, parts: entry.parts.toSpliced(place, 1, part) };
}

export const stepsWithPart = (
  entry: StepsEntry,
  place: number,
  change: (part: StepsPart) => StepsPart,
): StepsEntry => ({
  ...entry,
  parts: entry.parts.map((part, p) => (p === place ? change(part) : part)),
});

// --- The movements of a place ---

/** Its lines are in its blocks: a For Time, a Renfo, and the lifts of a Force part. */
const hasBlocks = (part: StepsPart) => stepsInBlocks(part) || part.type === "strength";

/** The movements, or the sets of a lift, that a place is about. */
export function stepsLinesAt(part: StepsPart, at: StepsPlace): readonly (StepsLine | StepsSetLine)[] {
  if (hasBlocks(part)) return part.blocks[at.block ?? 0]?.lines ?? [];
  return at.buyIn ? part.buyIn : part.lines;
}

/** The movements of a place that is not one of a Force part. */
export const stepsMovementsAt = (part: StepsPart, at: StepsPlace): readonly StepsLine[] =>
  stepsLinesAt(part, at).filter((line): line is StepsLine => !("sets" in line));

/** The part with other lines at this place. */
export function stepsWithLinesAt(
  part: StepsPart,
  at: StepsPlace,
  lines: readonly (StepsLine | StepsSetLine)[],
): StepsPart {
  if (hasBlocks(part)) {
    return { ...part, blocks: part.blocks.map((block, b) => (b === (at.block ?? 0) ? { ...block, lines } : block)) };
  }
  const movements = lines.filter((line): line is StepsLine => !("sets" in line));
  return at.buyIn ? { ...part, buyIn: movements } : { ...part, lines: movements };
}

/** The part with the line of this place: in place of the one that is changed, or at the end. */
export function stepsWithLineAt(part: StepsPart, at: StepsPlace, line: StepsLine | StepsSetLine): StepsPart {
  const lines = stepsLinesAt(part, at);
  return stepsWithLinesAt(part, at, at.line === undefined ? [...lines, line] : lines.with(at.line, line));
}

/** The part with a line moved up or down, or without it. */
export const stepsWithLineMoved = (part: StepsPart, at: StepsPlace, line: number, by: -1 | 1): StepsPart =>
  stepsWithLinesAt(part, at, moved(stepsLinesAt(part, at), line, by));
export const stepsWithoutLine = (part: StepsPart, at: StepsPlace, line: number): StepsPart =>
  stepsWithLinesAt(part, at, stepsLinesAt(part, at).toSpliced(line, 1));

export const stepsWithPartMoved = (entry: StepsEntry, place: number, by: -1 | 1): StepsEntry => ({
  ...entry,
  parts: moved(entry.parts, place, by),
});

function moved<T>(all: readonly T[], from: number, by: -1 | 1): readonly T[] {
  const [one, to] = [all[from], from + by];
  return one === undefined || to < 0 || to >= all.length ? all : all.toSpliced(from, 1).toSpliced(to, 0, one);
}

/** The block to fill after those that have movements: the empty one, or a new one. */
export function stepsWithBlockAdded(part: StepsPart, block: StepsBlock): { part: StepsPart; block: number } {
  const empty = part.blocks.findIndex(({ lines }) => lines.length === 0);
  return empty >= 0
    ? { part, block: empty }
    : { part: { ...part, blocks: [...part.blocks, block] }, block: part.blocks.length };
}

// --- The order of the pages ---

const isForce = (part: StepsPart | undefined) => part?.type === "strength";
const isRenfo = (part: StepsPart | undefined) => part?.type === "accessory";

/** The types that are one page alone, and that page. */
export const stepsSoleStep = (part: StepsPart | undefined): "rest" | "text" | null =>
  part?.type === "rest" ? "rest" : part?.type === "free_form" ? "text" : null;

/** « Renfo libre » with nothing but its Renfo: the date comes right after it. */
export const stepsIsFreeAlone = ({ renfo, parts }: StepsEntry) => renfo && parts.length === 1 && isRenfo(parts[0]);

/** A movement being added or changed, not a rest between two parts. */
const isAmong = (to: StepsPlace) => to.line !== undefined || to.movement !== undefined;

const listOf = (to: StepsPlace): StepsStep => (to.buyIn ? "buyIn" : "round");

/** The page a movement is given its figures on: a rest, sets of its own, or once in a round. */
function pageOf(part: StepsPart, to: StepsPlace): StepsStep {
  const line = to.line === undefined ? undefined : stepsMovementsAt(part, to)[to.line];
  if (line ? line.rests : to.rest) return "rest";
  return (line ? line.rows : part.bySets) ? "sets" : "figures";
}

/** The same movements, on another page. */
const here = ({ part, buyIn, block }: StepsPlace, to: Omit<StepsPlace, "part" | "buyIn" | "block">): StepsPlace => ({
  part,
  buyIn,
  block,
  ...to,
});

/** The first page of a part, to correct it. */
export function stepsFirstOf({ parts }: StepsEntry, part: number, from: StepsPlace["from"]): StepsPlace {
  const step = stepsSoleStep(parts[part]) ?? (parts[part]?.proposed && "part");
  if (step) return { step, part, from };
  return isRenfo(parts[part]) ? { step: "round", part, block: 0, from } : { step: "time", part, from };
}

/** The page after the type of a part. */
export const stepsAfterType = ({ parts, at }: StepsEntry, part: number): StepsPlace => ({
  step: stepsSoleStep(parts[part]) ?? (isRenfo(parts[part]) ? "round" : "time"),
  part,
  // One added from the summary goes back there.
  from: at.step === "type" ? at.from : undefined,
});

function toRound(part: StepsPart, { part: p, from }: StepsPlace): StepsPlace {
  if (isForce(part)) return { step: part.blocks[0]?.lift ? "lift" : "moves", part: p, block: 0, from };
  return { step: stepsInBlocks(part) || part.lines.length > 0 ? "round" : "moves", part: p, from };
}

/** Where « Continuer » leads; null to go back to the page this one was opened from. `ahead`: the session is to come. */
export function stepsNext(entry: StepsEntry, ahead: boolean): StepsPlace | null {
  const { at, parts } = entry;
  const part = parts[at.part];
  if (!part) return null;
  switch (at.step) {
    case "time":
      return part.withBuyIn ? { step: "buyIn", part: at.part, buyIn: true, from: at.from } : toRound(part, at);
    case "buyIn":
      return toRound(part, at);
    case "rest":
      return isAmong(at) ? null : { step: at.from ?? "parts", part: 0 };
    case "text":
    case "lift":
      return { step: at.from ?? "parts", part: 0 };
    case "round":
      if (at.from) return { step: at.from, part: 0 };
      return stepsIsFreeAlone(entry) ? afterParts(entry, ahead) : { step: "parts", part: 0 };
    case "moves":
      return at.back ? null : here(at, { step: listOf(at), from: at.from });
    case "series":
      return at.back ? null : { step: "lift", part: at.part, block: at.block, from: at.from };
    case "part":
      return { step: "summary", part: 0 };
    case "parts":
      return afterParts(entry, ahead);
    case "end":
      if (stepsAsksFirst(entry, ahead)) return { step: "rpe", part: 0 };
      return { step: at.from ?? (ahead ? "summary" : "rpe"), part: 0 };
    case "rpe":
      return { step: "summary", part: 0 };
    default:
      return null;
  }
}

function beforeRound(entry: StepsEntry, part: StepsPart): StepsPlace | null {
  const { at } = entry;
  if (at.block) return { step: isForce(part) ? "lift" : "round", part: at.part, block: at.block - 1 };
  if (isRenfo(part)) return entry.renfo && at.part === 0 ? null : { step: "type", part: at.part };
  return part.withBuyIn ? { step: "buyIn", part: at.part, buyIn: true } : { step: "time", part: at.part };
}

function beforeEnd(entry: StepsEntry): StepsPlace | null {
  if (entry.title !== null) return entry.onSummary ? { step: "summary", part: 0 } : null;
  return stepsIsFreeAlone(entry) ? { step: "round", part: 0 } : { step: "parts", part: 0 };
}

/** Where back leads when no page was left for this one, as in an entry taken up again; null to leave the entry. */
export function stepsBefore(entry: StepsEntry, ahead: boolean): StepsPlace | null {
  const { at, parts } = entry;
  const part = parts[at.part];
  switch (at.step) {
    case "type":
      if (at.part === 0) return null;
      return { step: entry.title === null ? "parts" : "summary", part: 0 };
    case "end":
      return beforeEnd(entry);
    case "rpe":
      return skipsEnd(entry, ahead) ? beforeEnd(entry) : { step: "end", part: 0 };
    case "part":
      return { step: "summary", part: 0 };
    case "summary":
      if (entry.onSummary) return null;
      if (!ahead) return { step: "rpe", part: 0 };
      return skipsEnd(entry, ahead) ? beforeEnd(entry) : { step: "end", part: 0 };
    case "parts": {
      const last = parts.length - 1;
      const sole = stepsSoleStep(parts[last]);
      if (sole) return { step: sole, part: last };
      const block = (parts[last]?.blocks.length ?? 1) - 1;
      return { step: isForce(parts[last]) ? "lift" : "round", part: last, block };
    }
  }
  if (!part) return null;
  const has = stepsLinesAt(part, at).length > 0;
  switch (at.step) {
    case "rest":
      return isAmong(at) ? here(at, { step: "round" }) : { step: "type", part: at.part };
    case "figures":
    case "sets":
      return here(at, { step: at.line === undefined ? "moves" : listOf(at) });
    case "moves":
      if (isForce(part)) return has ? here(at, { step: "lift" }) : beforeRound(entry, part);
      return at.buyIn || stepsInBlocks(part) || has ? here(at, { step: listOf(at) }) : beforeRound(entry, part);
    case "series":
      return { step: has ? "lift" : "moves", part: at.part, block: at.block, from: at.from };
    case "round":
    case "lift":
      return beforeRound(entry, part);
    case "buyIn":
      return { step: "time", part: at.part };
    default:
      return { step: "type", part: at.part };
  }
}

/** The place of a page of a Force part that speaks of a lift or of sets that are gone. */
function forcePlace(part: StepsPart, to: StepsPlace): StepsPlace {
  const block = Math.min(to.block ?? 0, part.blocks.length - 1);
  const lift = part.blocks[block];
  const place = { part: to.part, block, from: to.from };
  if (!lift?.lift || to.step === "moves") return { step: "moves", ...place };
  if (lift.lines.length === 0) return { step: "series", ...place };
  if (to.step === "series" && to.line !== undefined && !lift.lines[to.line]) return { step: "lift", ...place };
  return { ...to, ...place };
}

const OF_THE_SESSION: readonly StepsStep[] = ["parts", "end", "rpe", "summary"];

/**
 * The page asked for, or the one to show first: a part or a movement may be gone, and one left unfinished is asked for. A
 * part that was proposed has one page for its lists.
 */
function possible(entry: StepsEntry, to: StepsPlace): StepsPlace {
  const list = isForce(entry.parts[to.part]) ? "lift" : "round";
  const at = possibleOf(entry, to.step === "part" ? { ...to, step: list } : to);
  const lists = at.step === "round" || at.step === "lift";
  return lists && entry.parts[at.part]?.proposed ? { step: "part", part: at.part, from: at.from } : at;
}

function possibleOf({ parts }: StepsEntry, to: StepsPlace): StepsPlace {
  if (parts.length === 0 && to.step !== "type") return { step: "type", part: 0 };
  // The type of a part to come is asked for the next place only.
  if (to.step === "type") return { step: "type", part: Math.min(to.part, parts.length), from: to.from };
  if (OF_THE_SESSION.includes(to.step)) {
    if (stepsOnlyRests(parts)) return { step: "parts", part: 0 };
    for (const [p, part] of parts.entries()) {
      if (part.withBuyIn && part.buyIn.length === 0) return { step: "buyIn", part: p, buyIn: true };
      const problem = stepsProblemOf(part);
      if (!problem) continue;
      const block = "block" in problem ? problem.block : undefined;
      if (part.type === "free_form") return { step: "text", part: p };
      return isForce(part)
        ? forcePlace(part, { step: "lift", part: p, block: block ?? 0 })
        : { step: "round", part: p, block };
    }
    return to;
  }
  const part = parts[to.part];
  if (!part) return { step: "type", part: parts.length };
  const sole = stepsSoleStep(part);
  if (sole) return to.step === sole ? to : { step: sole, part: to.part, from: to.from };
  const list: StepsPlace = { step: listOf(to), part: to.part, buyIn: to.buyIn, block: to.block, from: to.from };
  const gone = to.line !== undefined && !stepsLinesAt(part, to)[to.line];
  if (["figures", "sets", "rest"].includes(to.step) && isRenfo(part) && isAmong(to)) {
    return gone ? list : { ...to, step: pageOf(part, to) };
  }
  if (to.step === "rest" || to.step === "text" || to.step === "sets") return { step: "time", part: to.part };
  // A Renfo has no page for its duration nor for a buy-in.
  if ((to.step === "time" || to.step === "buyIn") && isRenfo(part)) {
    return { step: "round", part: to.part, from: to.from };
  }
  if (isForce(part) && to.step !== "time") {
    return forcePlace(part, { ...to, step: to.step === "moves" || to.step === "series" ? to.step : "lift" });
  }
  if (to.step === "lift" || to.step === "series") return { step: "time", part: to.part };
  if (to.block !== undefined && to.block > part.blocks.length - 1) {
    return { step: "round", part: to.part, block: part.blocks.length - 1, from: to.from };
  }
  if (to.buyIn && !part.withBuyIn) return { step: "time", part: to.part };
  return (to.step === "figures" || to.step === "moves") && gone ? list : to;
}

/**
 * The entry on another page. A part given a type and nothing more, then left, is not kept, nor is a block left without a
 * movement.
 */
export function stepsArrive(entry: StepsEntry, to: StepsPlace): StepsEntry {
  let { parts } = entry;
  // Where a part is added from.
  const lists = to.step === "parts" || (to.step === "summary" && entry.title !== null);
  const least = lists ? 0 : entry.renfo && to.step === "round" ? to.part + 1 : parts.length;
  while (parts.length > least && !stepsIsStarted(parts.at(-1) as StepsPart)) parts = parts.slice(0, -1);
  if (OF_THE_SESSION.includes(to.step)) parts = parts.map(stepsWithoutEmptyBlocks);
  const tidy = { ...entry, parts };
  const at = possible(tidy, to);
  // What is being typed of a new movement is there again when the same one is chosen.
  const { typed } = entry;
  const same = typed && typed.at.line === undefined && JSON.stringify(typed.at) === JSON.stringify(at);
  const waits = typed?.at.line === undefined && at.step === "moves";
  return { ...tidy, at, typed: same || waits ? typed : null };
}

// --- A field that was refused ---

/** A page, and the field of it that says the error. */
export interface StepsRefused {
  readonly at: StepsPlace;
  readonly field: StepsField;
}

/** `list`: the movements or the sets as a whole. A score is said on the part of this index. */
export type StepsField =
  | "date"
  | "notes"
  | "parts"
  | "duration"
  | "times"
  | "rest"
  | "text"
  | "list"
  | "rounds"
  | "seconds"
  | "n"
  | "load"
  | "sets"
  | "reps"
  | "pct"
  | `score-${"rounds" | "extra" | "total" | "tiles" | "time" | "missing"}-${number}`;

/** The field of the score of a part that says what `stepsCheckScore` found. */
export function stepsScoreField(part: StepsPart, p: number, code: SessionError): StepsField {
  if (part.type === "for_time") return `score-${stepsIsCapped(part) ? "missing" : "time"}-${p}`;
  if (stepsUnitOf(part) === "reps") return `score-total-${p}`;
  if (code === "lastRoundInvalid" || code === "lastRoundOverCount") return `score-tiles-${p}`;
  return `score-${code === "extraRepsInvalid" || code === "lastRoundOverRound" ? "extra" : "rounds"}-${p}`;
}

/**
 * Where the entry says an error of `sessionInputValidate`: `field` is the one of `partFormViewFieldOf`, without its part,
 * or "date", "notes" and "add-h" for the session. What the pages check themselves never comes here, but for a rule that
 * one of them would lack.
 */
export function stepsRefusedAt(entry: StepsEntry, p: number | null, field: string): StepsRefused {
  if (field === "add-h") return { at: { step: "parts", part: 0 }, field: "parts" };
  if (field === "date") return { at: { step: "end", part: 0 }, field: "date" };
  const part = p === null ? undefined : entry.parts[p];
  if (p === null || !part) return { at: { step: "summary", part: 0 }, field: "notes" };
  const end = (name: "rounds" | "extra" | "total" | "tiles" | "time" | "missing"): StepsRefused => ({
    at: { step: "end", part: 0 },
    field: `score-${name}-${p}`,
  });
  const time = (name: StepsField): StepsRefused => ({ at: { step: "time", part: p }, field: name });

  if (isForce(part)) return forceRefusedAt(part, p, field);
  const line = /^mv([0-9]+)-/.exec(field);
  if (line) return lineRefusedAt(part, p, Number(line[1]) - 1, field);
  const block = /^b([0-9]+)-rounds$/.exec(field);
  if (block) return { at: { step: "round", part: p, block: Number(block[1]) - 1 }, field: "rounds" };
  if (field.startsWith("lr")) return end("tiles");
  switch (field) {
    case "totalreps":
      return end("total");
    case "rounds":
    case "reps":
      return end(stepsUnitOf(part) === "reps" ? "total" : field === "reps" ? "extra" : "rounds");
    case "time-min":
    case "out-finished":
      return end("time");
    case "missing":
    case "capreps":
      return end("missing");
    case "times":
      return time("times");
    case "cap-min":
    case "dur-min":
    case "count":
    case "len":
      return time("duration");
    case "rest":
      return { at: { step: "rest", part: p }, field: "rest" };
    case "desc":
      if (part.type === "free_form") return { at: { step: "text", part: p }, field: "text" };
  }
  return { at: { step: "round", part: p }, field: "list" };
}

function lineRefusedAt(part: StepsPart, p: number, posted: number, field: string): StepsRefused {
  // The buy-in is before the round, and the blocks one after the other.
  const before = part.withBuyIn && !stepsInBlocks(part) ? part.buyIn.length : 0;
  const places: StepsPlace[] = stepsInBlocks(part)
    ? part.blocks.flatMap((block, b) =>
        block.lines.map((_, line): StepsPlace => ({ step: "figures", part: p, block: b, line })),
      )
    : [
        ...part.buyIn.slice(0, before).map((_, line): StepsPlace => ({ step: "figures", part: p, buyIn: true, line })),
        ...part.lines.map((_, line): StepsPlace => ({ step: "figures", part: p, line })),
      ];
  const at = places[posted];
  const line = at && stepsMovementsAt(part, at)[at.line ?? 0];
  if (!at || !line) return { at: { step: "round", part: p }, field: "list" };
  if (field.endsWith("-int")) return { at, field: "seconds" };
  const step = stepsInTurn(part) ? "figures" : pageOf(part, at);
  if (step !== "figures") return { at: { ...at, step }, field: step === "rest" ? "rest" : "list" };
  return { at, field: field.includes("-q") && line.load === "barbell" ? "load" : "n" };
}

function forceRefusedAt(part: StepsPart, p: number, field: string): StepsRefused {
  if (field === "fcap-min") return { at: { step: "time", part: p }, field: "duration" };
  const lift = /^lift([0-9]*)$/.exec(field);
  if (lift) return { at: { step: "lift", part: p, block: Math.max(0, Number(lift[1] || 1) - 1) }, field: "list" };
  const set = /^s([0-9]+)-(reps|pct|load)$/.exec(field);
  let left = Number(set?.[1] ?? 0) - 1;
  if (set) {
    for (const [block, { lines }] of part.blocks.entries()) {
      for (const [line, each] of lines.entries()) {
        const sets = "sets" in each ? Number(each.sets) : 0;
        if (left < sets)
          return { at: { step: "series", part: p, block, line }, field: set[2] as "reps" | "pct" | "load" };
        left -= sets;
      }
    }
  }
  return { at: { step: "lift", part: p, block: part.blocks.length - 1 }, field: "list" };
}

const ORDER: readonly StepsStep[] = [
  "type",
  "part",
  "time",
  "rest",
  "text",
  "buyIn",
  "round",
  "moves",
  "figures",
  "sets",
  "lift",
  "series",
  "parts",
  "end",
  "rpe",
  "summary",
];

/** The first one that the athlete comes to, in the order of the pages. */
export const stepsFirstRefused = (refused: readonly StepsRefused[]): StepsRefused | null => {
  const key = ({ at }: StepsRefused) =>
    (OF_THE_SESSION.includes(at.step) ? 99 : at.part) * 100 + ORDER.indexOf(at.step);
  return refused.toSorted((a, b) => key(a) - key(b))[0] ?? null;
};
