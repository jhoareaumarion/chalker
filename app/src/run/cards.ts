import { partTextDuration } from "../rules/part-text";
import type { PlayedStep, RunPlan } from "../rules/run-plan";
import {
  type PlayedSet,
  type RunProgress,
  runMinutes,
  runNextPart,
  runPartEnd,
  runSecondsLeft,
  runSets,
  runSteps,
} from "../rules/run-progress";
import { runPlanned, runStepView } from "../rules/run-screen";
import type { RunWodTile } from "../rules/run-text";
import { type RunSpan, runTimeline } from "../rules/run-timeline";
import type { SessionPart } from "../rules/session";
import { sessionPartLines } from "../rules/session";
import { wodClockAt, wodClockLine } from "../rules/wod-clock";
import runCard from "../texts/runCard.fr.json";
import { reader } from "../texts/texts";
import { runWords } from "./words";

// The notification of a run (#1122, mockups notification-seance.html and seance-appli-ecrans.html), written before it is
// needed: the phone shows these cards and rings by itself, each at its instant, with the page asleep (RunService.java).

const texts = reader(runCard);

/** What can be pressed on the notification: presses of the run, the same as on its screens. */
export type CardPress = "pause" | "more" | "main";

export interface RunCard {
  /** When it replaces the one before, in ms since 1970. */
  readonly at: number;
  /** The step it shows: a button pressed on a card that is no longer the one of the run does nothing. */
  readonly key: string;
  readonly title: string;
  readonly text: string;
  /** At the top of the screen, when no time goes by; null for the icon alone. */
  readonly chip: string | null;
  /** The time to show, from `from` when it goes up, to `to` when it goes down; null without one, or when it stands still. */
  readonly clock: { readonly counts: "up" | "down"; readonly from: number; readonly to: number } | null;
  /** The bar: how much of `total` is done as the card comes, in ms, and whether it moves; null without one. */
  readonly bar: { readonly done: number; readonly total: number; readonly moves: boolean } | null;
  readonly buttons: readonly { readonly press: CardPress; readonly text: string }[];
  /** False for the last one, which can be swiped away. */
  readonly isOngoing: boolean;
}

/** The phone rings, once. */
export interface RunRing {
  readonly at: number;
  /** What the notification of the end says; null for a beep alone, between two intervals or before an effort. */
  readonly alert: { readonly title: string; readonly text: string } | null;
}

export interface RunCards {
  readonly cards: readonly RunCard[];
  readonly rings: readonly RunRing[];
}

/** What the card says once a button was pressed and the page does not answer. */
export const lateText = texts("Late");

export const channels = { run: texts("Channel.Run"), end: texts("Channel.End") };

/** What the notification shows and when it rings from now on, if nobody touches anything. */
export function runCards(plan: RunPlan, progress: RunProgress, now: number): RunCards {
  const timeline = runTimeline(plan, progress, now);
  const cards: RunCard[] = [];
  const rings: RunRing[] = [];
  for (const [i, span] of timeline.entries()) {
    const before = timeline[i - 1];
    if (before) rings.push({ at: span.at, alert: endOf(plan, before.progress, span) });
    const drawn = cardsOf(plan, span);
    cards.push(...drawn);
    // A new interval of a WOD, and the planned time of a hold that may last longer.
    for (const { at } of drawn.slice(1)) rings.push({ at, alert: null });
    const bonus = bonusOf(plan, span);
    if (bonus !== null) rings.push({ at: bonus, alert: null });
    // Without a cap, a For Time has no end to announce, nor anything after it.
    const part = partOf(span.progress);
    if (currentOf(plan, span.progress)?.step.clock?.isOpen && part?.endsAt && !part.preparing) break;
  }
  return { cards, rings: rings.toSorted((a, b) => a.at - b.at) };
}

/** The step a card is for: its part, its place, and what is being done of it. */
export function cardKey({ screen, part, parts }: RunProgress): string {
  const own = parts[part];
  const doing = own && [own.step, own.preparing && "ready", own.paused && "paused", own.asks].filter(Boolean).join(" ");
  return [screen, part, doing, own && own.leftSeconds !== null && "timed"].filter((said) => said !== false).join(":");
}

const partOf = ({ parts, part }: RunProgress) => parts[part];
const currentOf = (plan: RunPlan, progress: RunProgress): PlayedSet | undefined =>
  progress.screen === "step" ? runSets(plan, progress)[partOf(progress)?.step ?? -1] : undefined;

function cardsOf(plan: RunPlan, { at, progress }: RunSpan): readonly RunCard[] {
  const { screen, part: index } = progress;
  const part = partOf(progress);
  const key = cardKey(progress);
  const still = { at, key, clock: null, bar: null, isOngoing: true } as const;
  if (screen !== "start" && screen !== "step") {
    const minutes = runMinutes(progress, at);
    const said = minutes === null ? texts("Save.Text.Short") : texts("Save.Text", texts("Minutes", String(minutes)));
    return [{ ...still, title: texts("Save"), text: said, chip: null, buttons: [], isOngoing: false }];
  }
  // On « Ta séance », the part that was left is drawn as it waits; its buttons are in the app.
  const inApp = screen === "start";
  const drawn: RunProgress = inApp ? { ...progress, screen: "step" } : progress;
  const set = currentOf(plan, drawn);
  if (!part || !set) {
    // The part is over: what is left is in the app.
    const title = plan.parts[index]?.title ?? "";
    return [{ ...still, title, text: texts("Save.Text.Short"), chip: null, buttons: [] }];
  }
  if (part.asks !== null) {
    const title = part.asks === "reserve" ? texts("Reserve") : titleOf(plan, drawn, set);
    return [{ ...still, title, text: texts("Answer"), chip: texts("Go.Chip"), buttons: [] }];
  }
  const { step } = set;
  const said = { title: titleOf(plan, drawn, set), text: textOf(plan, drawn, set) };
  const buttons = inApp ? [] : buttonsOf(plan, drawn, step);
  const left = runSecondsLeft(part, at);
  const total = (part.preparing ? plan.settings.countdownSeconds : (step.maxSeconds ?? step.seconds ?? 0)) * 1000;
  // Without a timer, or once it is over.
  if (left === null || left === 0 || total === 0) return [{ ...still, ...said, chip: texts("Go.Chip"), buttons }];
  const clock = part.preparing ? null : step.clock;
  if (part.endsAt === null) {
    const spent = total - (part.leftSeconds ?? 0) * 1000;
    const place = clock && clock.counts === "down" ? wodClockAt(clock, left) : null;
    const shown = clock?.counts === "up" ? clock.seconds - left : (place?.left ?? left);
    const paused = texts(clock?.counts === "up" ? "Paused.Spent" : "Paused.Left", partTextDuration(shown));
    const bar = place
      ? { done: (place.seconds - place.left) * 1000, total: place.seconds * 1000, moves: false }
      : { done: spent, total, moves: false };
    const text = titleOf(plan, drawn, set, place?.interval);
    return [{ ...still, title: paused, text, chip: texts("Pause"), bar: clock?.isOpen ? null : bar, buttons }];
  }
  const { endsAt } = part;
  const startedAt = endsAt - total;
  const running = { ...still, ...said, chip: null, buttons };
  if (clock?.counts === "up") {
    const bar = clock.isOpen ? null : { done: at - startedAt, total, moves: true };
    return [{ ...running, clock: { counts: "up", from: startedAt, to: endsAt }, bar }];
  }
  if (!clock?.intervals) {
    return [
      {
        ...running,
        clock: { counts: "down", from: startedAt, to: endsAt },
        bar: { done: at - startedAt, total, moves: true },
      },
    ];
  }
  // A card for each interval that is left.
  let from = startedAt;
  return clock.intervals.flatMap((seconds, i): RunCard[] => {
    const [begins, to] = [from, from + seconds * 1000];
    from = to;
    if (to <= at) return [];
    const shownAt = Math.max(at, begins);
    return [
      {
        ...running,
        at: shownAt,
        title: titleOf(plan, drawn, set, i + 1),
        text: textOf(plan, drawn, set, i + 1),
        clock: { counts: "down", from: begins, to },
        bar: { done: shownAt - begins, total: seconds * 1000, moves: true },
      },
    ];
  });
}

/** When a loaded hold has lasted what was planned, if that is still to come. */
function bonusOf(plan: RunPlan, { at, progress }: RunSpan): number | null {
  const step = currentOf(plan, progress)?.step;
  const part = partOf(progress);
  if (!step?.maxSeconds || !part || part.endsAt === null || part.preparing) return null;
  const bonus = part.endsAt - (step.maxSeconds - (step.seconds ?? 0)) * 1000;
  return bonus > at && bonus < part.endsAt ? bonus : null;
}

/** « Back squat · série 2 sur 5 »: its place among the sets of its movement. */
function setName(plan: RunPlan, progress: RunProgress, index: number): string {
  const { name, at, of } = placeOf(plan, progress, index);
  return of > 1 ? texts("Set", name, String(at), String(of)) : name;
}

function placeOf(plan: RunPlan, progress: RunProgress, index: number) {
  const part = partOf(progress);
  const sets = runSets(plan, progress).slice(0, part ? runPartEnd(part) : 0);
  const planned = sets[index]?.step.name;
  const same = sets.flatMap(({ step }, i) => (step.kind !== "rest" && step.name === planned ? [i] : []));
  return { name: sets[index]?.name ?? "", at: same.indexOf(index) + 1, of: same.length };
}

const wodTitle = (plan: RunPlan, { part }: RunProgress) =>
  plan.parts[part]?.wod?.scoreTitle.replace(/ · $/, "") ?? plan.parts[part]?.title ?? "";

function titleOf(plan: RunPlan, progress: RunProgress, { step, name }: PlayedSet, interval?: number): string {
  const part = partOf(progress);
  const index = part?.step ?? 0;
  if (step.kind === "rest") {
    const next = nextOf(plan, progress);
    if (next === null) return texts("Rest.Last");
    if (next.part !== null) return texts("Rest", next.title);
    const { at, of } = placeOf(plan, progress, index + 1);
    return texts("Rest", of > 1 ? texts("Set.Of", String(at), String(of)) : next.title);
  }
  if (part?.preparing) return texts("Ready", step.kind === "wod" ? wodTitle(plan, progress) : name);
  if (step.kind !== "wod") return setName(plan, progress, index);
  if (interval === undefined || !step.clock?.intervals) return wodTitle(plan, progress);
  const isEmom = plan.parts[progress.part]?.part.type === "emom";
  return texts(
    isEmom ? "Interval" : "Round",
    plan.parts[progress.part]?.title ?? "",
    String(interval),
    String(step.clock.intervals.length),
  );
}

/** What comes after this step: another of its part, or another part; null at the end of the run. */
function nextOf(plan: RunPlan, progress: RunProgress) {
  const part = partOf(progress);
  if (!part) return null;
  const { step } = part;
  const set = step + 1 < runPartEnd(part) ? runSets(plan, progress)[step + 1] : undefined;
  if (set && !runSteps(plan, progress)[step]?.betweenParts) return { part: null, title: set.name, set };
  const following = runNextPart(progress);
  return following === null ? null : { part: following, title: plan.parts[following]?.title ?? "", set: null };
}

/** What is asked of a set, « 5 reps · 85 kg »; from its planned time to its longest for a loaded hold. */
function planned(set: PlayedSet): string {
  const said = runPlanned(runWords, set);
  const { seconds, maxSeconds } = set.step;
  if (!seconds || !maxSeconds) return said;
  const [least, most] = [partTextDuration(seconds), partTextDuration(maxSeconds)];
  return said.replace(least, texts("Range", least, most));
}

/** « Back squat · 5 reps · 85 kg »; the first line of a part in words. */
function asked(set: PlayedSet): string {
  if (set.step.kind === "free") return firstLine(set.step.detail) || set.name;
  return [set.name, planned(set)].filter(Boolean).join(" · ");
}
const firstLine = (text: string) => text.trim().split("\n")[0] ?? "";

function textOf(plan: RunPlan, progress: RunProgress, set: PlayedSet, interval?: number): string {
  const { step } = set;
  const next = nextOf(plan, progress);
  if (step.kind === "rest") {
    if (next === null) return "";
    return next.set ? asked(next.set) : partNames(plan, next.part);
  }
  if (step.kind === "wod") return wodText(plan, progress.part, interval);
  if (step.kind === "free") return firstLine(step.detail);
  const said = planned(set);
  // While getting ready, the set is what is told.
  if (partOf(progress)?.preparing) {
    const { at, of } = placeOf(plan, progress, partOf(progress)?.step ?? 0);
    return [said, of > 1 ? texts("Set.Of", String(at), String(of)) : ""].filter(Boolean).join(" · ");
  }
  const after = next?.set?.step;
  const then =
    after?.kind === "rest"
      ? after.seconds
        ? texts("Then.Rest", partTextDuration(after.seconds))
        : ""
      : next && next.title !== set.name
        ? texts("Then", next.title)
        : "";
  return [said, then].filter(Boolean).join(" · ");
}

/** « Wall ball, Burpee, Row ». */
function partNames(plan: RunPlan, index: number): string {
  const { wod, steps = [] } = plan.parts[index] ?? {};
  if (wod) return wodText(plan, index);
  const names = steps.filter(({ kind }) => kind !== "rest" && kind !== "free").map(({ name }) => name);
  return [...new Set(names)].join(", ") || firstLine(steps.find(({ kind }) => kind === "free")?.detail ?? "");
}

/** Its movements; for an interval of an EMOM, what it asks. */
function wodText(plan: RunPlan, index: number, interval?: number): string {
  const { wod } = plan.parts[index] ?? {};
  if (!wod) return "";
  const { part, movements } = wod;
  if (movements.length === 0) return firstLine(part.description ?? "");
  if (part.type !== "emom" || interval === undefined) return movements.map(({ name }) => name).join(", ");
  const line = wodClockLine(part, interval);
  if (line !== null) {
    // The movements of a WOD are told without its rests.
    const isRest = restsOf(part);
    if (isRest[line]) return plan.restName;
    const own = movements[line - isRest.slice(0, line).filter(Boolean).length];
    return own ? counted(own) : "";
  }
  return movements.map(counted).join(", ");
}

/** « 12 Kettlebell swing », without its load: the line is short. */
const counted = ({ scheme, name }: RunWodTile) => `${scheme.split(" · ")[0]} ${name}`.trim();

const restsOf = (part: SessionPart) => sessionPartLines(part).map(([line]) => line.restSeconds !== null);

/** A set in max whose reps are not noted has no button: they are noted in the app. */
function buttonsOf(plan: RunPlan, progress: RunProgress, step: PlayedStep): RunCard["buttons"] {
  const part = partOf(progress);
  if (step.isMax && currentOf(plan, progress)?.reps === null) return [];
  const { main } = runStepView(runWords, plan, progress);
  const isRest = step.kind === "rest";
  const button = { press: "main", text: isRest ? texts("Skip") : (main?.text ?? "") } as const;
  const isTimed = part !== undefined && part.leftSeconds !== null && runSecondsLeft(part, 0) !== null;
  if (!part || !isTimed || (part.endsAt === null && part.leftSeconds === 0)) return main ? [button] : [];
  const pause = { press: "pause", text: texts(part.endsAt === null ? "Resume" : "Pause") } as const;
  // An AMRAP and an EMOM end by themselves: they are ended before in the app alone.
  const canEnd = step.clock === null || part.preparing || step.clock.counts === "up";
  const more = isRest && part.endsAt !== null ? [{ press: "more", text: texts("More") } as const] : [];
  return [pause, ...more, ...(canEnd ? [button] : [])];
}

/** What is said as a timer ends, `span` being what follows it. */
function endOf(plan: RunPlan, before: RunProgress, { progress }: RunSpan): RunRing["alert"] {
  const ended = currentOf(plan, before);
  if (!ended || partOf(before)?.preparing) return null;
  const { step, name } = ended;
  const next = currentOf(plan, progress);
  const isResting = next?.step.kind === "rest";
  const follows = () => {
    if (isResting) return texts("End.Resting", partTextDuration(next.step.seconds ?? 0));
    if (!next) return progress.screen === "score" ? texts("End.Score") : texts("Save");
    if (progress.part !== before.part) return texts("End.Go", plan.parts[progress.part]?.title ?? "");
    return texts("End.Go", asked(next));
  };
  const title = () => {
    if (step.kind === "rest") return texts("End.Rest");
    if (step.clock?.counts === "up") return texts("End.Cap");
    if (step.clock) return texts("End.Wod", plan.parts[before.part]?.part.type === "emom" ? "EMOM" : "AMRAP");
    return texts("End.Effort", name);
  };
  return { title: title(), text: follows() };
}
