import type { BenchmarkCatalogue } from "./benchmark-catalogue";
import { type FilledData, filledEntryPartsOf } from "./filled-entry";
import { kilogramsParse } from "./kilograms";
import type { Movement } from "./movement";
import { type MovementChoice, movementChoicesFind, newMovementChoices } from "./movement-choices";
import { NEW_MOVEMENT_PREFIX, newSessionResolve } from "./new-session";
import { type Draw, planMove } from "./plan-draw";
import { type Plan, type PlanSummary, planPropose } from "./plan-proposal";
import type { LiftSets } from "./session";
import { newPartForm, type PartForm } from "./session-form";
import type { StepsBlock, StepsLine, StepsPart, StepsSetLine, StepsSource } from "./session-steps";
import { stepsShapeOf } from "./steps-correct";
import { stepsPartForms } from "./steps-rules";

// Plan.cshtml.cs and steps-edit.js: a proposed session as the steps of an entry hold it, and another movement on one of
// its lines (ADR 0056). The site asks its server for that movement; here it is worked out at once, on the phone.

/** The time of an entry: the instant, and the same one on the phone, "2026-12-24T18:30:00". */
export interface PlanStepsNow {
  readonly now: string;
  readonly localNow: string;
}

/** The proposal as the entry opens on it; `summary` is null when nothing can be done in the area. */
export function planStepsOf(
  plan: Plan,
  data: FilledData,
  { now, localNow }: PlanStepsNow,
  newId: () => string,
): { readonly parts: readonly StepsPart[]; readonly summary: PlanSummary | null } | null {
  const { parts, summary } = planPropose(plan);
  if (!summary) return { parts: [], summary };
  const steps = proposedParts(parts, data, { now, localNow }, newId);
  return steps && { summary, parts: steps };
}

/** The parts of a proposal as steps, each marked as proposed; those of a PR session too. */
export function proposedParts(
  forms: readonly PartForm[],
  data: FilledData,
  { now, localNow }: PlanStepsNow,
  newId: () => string,
): readonly StepsPart[] | null {
  return (
    filledEntryPartsOf(forms, data, now, localNow, newId)?.map((part) => {
      const marked = isDrawn(part)
        ? withLines(part, (line) => (line.rests ? line : { ...line, proposed: true }))
        : part;
      return { ...marked, proposed: { shape: stepsShapeOf(part), drawn: [] } };
    }) ?? null
  );
}

/**
 * The sets of a proposed Force part of one lift as they stand, for its card; null for any other part, and for one
 * whose sets cannot be read.
 */
export function planStepsLiftSets(part: StepsPart): LiftSets | null {
  const [block, ...others] = part.blocks;
  const lift = block?.lift;
  if (part.proposed === undefined || part.type !== "strength" || !lift || others.length > 0) return null;
  const sets = block.lines
    .filter((line): line is StepsSetLine => "sets" in line)
    .flatMap((line) => Array.from({ length: Number(line.sets) || 0 }, () => line))
    .map((line) => ({
      reps: Number(line.reps),
      load: kilogramsParse(line.load.trim(), true),
      isWarmup: line.warm,
    }));
  if (sets.length === 0 || sets.some((s) => s.load.problem !== null || !(s.reps > 0))) return null;
  return {
    sets: sets.map(({ reps, load, isWarmup }, position) => ({
      movementId: lift.id,
      position,
      reps,
      loadKg: load.value,
      isWarmup,
    })),
  };
}

/** How long a PR session takes, the caps of its parts; null once a part is not a Force, or without a lift. */
export function planStepsPrLength(parts: readonly StepsPart[]): { lifts: number; minutes: number } | null {
  const lifts = parts.flatMap((p) => (p.type === "strength" ? p.blocks.flatMap((b) => b.lift ?? []) : []));
  if (lifts.length === 0 || parts.some((p) => p.type !== "strength")) return null;
  return { lifts: lifts.length, minutes: parts.reduce((sum, p) => sum + Number(p.duration), 0) };
}

/** A part whose movements can be drawn: a Renfo of the proposal, unless it is the warm-up. */
export const planStepsIsDrawn = (part: StepsPart): boolean => part.proposed !== undefined && isDrawn(part);

const isDrawn = ({ type, warm }: StepsPart) => type === "accessory" && warm !== true;

/** A part of the proposal that the athlete changed: « modifié » on its card. */
export const planStepsIsChanged = (part: StepsPart): boolean =>
  part.proposed !== undefined && stepsShapeOf(part) !== part.proposed.shape;

/** The part with another movement; "nothing" when there is nothing else to draw; null when the line cannot change. */
export type PlanStepsMoved = StepsPart | "nothing" | null;

/**
 * Another movement on a line of a proposed part, with the reps and the load that the proposal would give it. `next` is the
 * id of a movement, « new:Planche sur sable » for one the catalogue lacks, or draws among those that fit.
 */
export function planStepsMove(
  plan: Plan,
  parts: readonly StepsPart[],
  at: { readonly part: number; readonly block: number; readonly line: number },
  next: string | Draw,
  data: { readonly source: StepsSource; readonly benchmarks: BenchmarkCatalogue },
  { now, localNow }: PlanStepsNow,
): PlanStepsMoved {
  const part = parts[at.part];
  if (!part || !planStepsIsDrawn(part)) return null;

  // The movements that are not in the catalogue yet are added for the time of the change.
  let count = 0;
  const newId = () => `added-${++count}`;
  const chosen = typeof next === "string" ? [newPartForm({ type: "accessory", movements: [next] })] : [];
  const resolved = newSessionResolve([...stepsPartForms(parts, true), ...chosen], plan.data.movements, "", now, newId);
  const known = withMovements(plan, resolved.added);
  const forms = resolved.parts.slice(0, parts.length);
  const choice = typeof next === "string" ? choiceOf(known, resolved.parts.at(-1)?.movements[0]) : next;
  if (choice === null) return null;

  const line = part.blocks.slice(0, at.block).reduce((sum, { lines }) => sum + lines.length, at.line);
  const changed = planMove(known, forms, at.part, line, part.proposed?.drawn ?? [], choice, data.benchmarks);
  if (!changed) return null;
  if (!changed.part) return "nothing";

  const { choices } = known;
  const source: StepsSource = { ...data.source, movement: (id) => movementChoicesFind(choices, id) };
  const [given] = filledEntryPartsOf([changed.part], { ...data, choices, source }, now, localNow, newId) ?? [];
  if (!given) return null;
  const before = linesOf(part);
  let i = 0;
  const after = withLines(given, ({ proposed: _, ...each }) => {
    const added = resolved.added.find(({ id }) => id === each.id);
    return {
      ...each,
      ...(added && { id: `${NEW_MOVEMENT_PREFIX}${added.name}` }),
      ...(before[i++]?.proposed && { proposed: true as const }),
    };
  });
  return { ...after, proposed: { shape: part.proposed?.shape ?? "", drawn: changed.drawn } };
}

const choiceOf = (plan: Plan, id: string | null | undefined): MovementChoice | null =>
  movementChoicesFind(plan.choices, id ?? null);

function withMovements(plan: Plan, added: readonly Movement[]): Plan {
  if (added.length === 0) return plan;
  const movements = new Map([...plan.data.movements, ...added.map((movement) => [movement.id, movement] as const)]);
  const choices = newMovementChoices(movements.values(), plan.data.catalogue);
  return { ...plan, data: { ...plan.data, movements }, choices };
}

const linesOf = ({ blocks }: StepsPart): readonly StepsLine[] =>
  blocks.flatMap(({ lines }) => lines.filter((line): line is StepsLine => !("sets" in line)));

const withLines = (part: StepsPart, change: (line: StepsLine) => StepsLine): StepsPart => ({
  ...part,
  blocks: part.blocks.map(
    (block): StepsBlock => ({ ...block, lines: block.lines.map((line) => ("sets" in line ? line : change(line))) }),
  ),
});
