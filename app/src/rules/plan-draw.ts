import type { BenchmarkCatalogue } from "./benchmark-catalogue";
import { type Movement, movementKeyOf } from "./movement";
import { movementCatalogueFind } from "./movement-catalogue";
import { type MovementChoice, movementChoicesFind, movementChoiceTakesReps } from "./movement-choices";
import { partTextDuration } from "./part-text";
import { planHold, planLoad } from "./plan-loads";
import {
  areaFilter,
  choiceNamed,
  ofSkill,
  type Plan,
  planDefaultFor,
  planPracticeText,
  planPrescriptionOf,
  planRepsOf,
  planTarget,
  planWhy,
} from "./plan-proposal";
import { quantityCode } from "./quantity";
import { type Prescription, prescriptionEquals } from "./renfo-planner";
import {
  type RenfoAlternatives,
  renfoPlannerAlternatives,
  renfoPlannerAlternativesForLifts,
  renfoPlannerIsHeld,
  renfoPlannerPracticeOfMovement,
} from "./renfo-planner-rules";
import type { SessionPart } from "./session";
import {
  type PartForm,
  partFormAlignReps,
  partFormFrom,
  partFormOneQuantityPerLine,
  partFormReplace,
  partFormReset,
  partFormToFields,
} from "./session-form";
import { sessionInputValidate } from "./session-input";

// Pages/Sessions/Plan.cshtml.cs: another movement on a line of a proposed Renfo, drawn at random or chosen (ADR 0056).

/** Chooses one of `count` things: an index from 0. */
export type Draw = (count: number) => number;

/** A part, and the movements that draws took off it, which come back only once every other was drawn. */
export interface DrawnPart {
  readonly part: PartForm;
  readonly drawn: readonly string[];
  /** `planWhy` of the movement that came. */
  readonly why: string | null;
}

/**
 * Another movement on a line of one of the `parts` of a proposal: `next` is one of the choices, or draws among those that
 * fit. A draw offers nothing that is already in the session. Gives `part` null when there is nothing else to draw. Null for
 * a line that cannot change: not one of a Renfo part, or the warm-up, or a rest; or for a part that breaks a rule.
 */
export function planMove(
  plan: Plan,
  parts: readonly PartForm[],
  index: number,
  line: number,
  drawn: readonly string[],
  next: MovementChoice | Draw,
  benchmarks: BenchmarkCatalogue | null,
): DrawnPart | { readonly part: null; readonly drawn: readonly string[] } | null {
  const { choices } = plan;
  const given = parts[index];
  const alone = given && asSaved(plan, given, benchmarks);
  if (alone?.type !== "accessory" || alone.isWarmup) return null;

  // The steps count a Renfo in rounds, the proposal in times: as saved, they are one.
  const form = partFormFrom(alone, new Map());
  const old = movementChoicesFind(choices, form.movements[line] ?? null);
  if (!old || old.isRest) return null;

  let changed: DrawnPart;
  if (typeof next === "function") {
    const now = parts.map((part, i) => (i === index ? form : part));
    const found = planDraw(plan, now, index, line, drawn, next);
    if (!found) return { part: null, drawn };
    changed = found;
  } else {
    if (next.isRest) return null;
    const replaced = partFormReplace(form, line, next, choices, planDefaultFor(plan));
    changed = { part: planReplaced(plan, replaced, line, next, old), drawn, why: whyOf(plan, next.name, old.name) };
  }
  const part = partFormOneQuantityPerLine(changed.part, choices, planDefaultFor(plan));
  return asSaved(plan, part, benchmarks) ? { ...changed, part } : null;
}

/** The part a plan of it alone would hold; null when a rule refuses it. */
function asSaved({ choices }: Plan, form: PartForm, benchmarks: BenchmarkCatalogue | null): SessionPart | null {
  // Any day to come: the date is not a part of the answer, and neither are the ids.
  const [now, later] = ["2026-01-01T00:00", "2026-01-02T00:00"];
  const fields = [partFormToFields(form, choices)];
  return sessionInputValidate(later, null, fields, now, true, true, benchmarks, () => "").value?.parts[0] ?? null;
}

/** Whether a draw would find another movement for a line. */
export function planCanDraw(plan: Plan, parts: readonly PartForm[], index: number, line: number): boolean {
  const part = parts[index];
  const current = part && movementChoicesFind(plan.choices, part.movements[line] ?? null);
  return !!current && !current.isRest && alternatives(plan, parts, part, current.name, []).names.length > 0;
}

/** Draws another movement for a line of the part at `index`; null when there is none, for a rest or for the warm-up. */
export function planDraw(
  plan: Plan,
  parts: readonly PartForm[],
  index: number,
  line: number,
  drawn: readonly string[],
  draw: Draw,
): DrawnPart | null {
  const { choices } = plan;
  const part = parts[index];
  const current = part && movementChoicesFind(choices, part.movements[line] ?? null);
  if (!part || part.warmup || !current || current.isRest) return null;
  const { names, restarted } = alternatives(plan, parts, part, current.name, drawn);
  if (names.length === 0) return null;
  const name = names[draw(names.length)];
  if (name === undefined) throw new RangeError("The draw is out of the list");
  return {
    part: planReplaced(plan, part, line, choiceNamed(choices, name), current),
    drawn: [...(restarted ? [] : drawn), current.name],
    why: whyOf(plan, name, current.name),
  };
}

/** Null for the practice of a skill, whose reps are its own. */
function whyOf(plan: Plan, name: string, replaced: string): string | null {
  const { skills, types, progress, data } = plan;
  if (renfoPlannerPracticeOfMovement(name, skills, types, progress, data.catalogue, ofSkill(plan))) return null;
  return planWhy(plan, name, planPrescriptionOf(plan, name, replaced));
}

function alternatives(
  plan: Plan,
  parts: readonly PartForm[],
  part: PartForm,
  current: string,
  drawn: readonly string[],
): RenfoAlternatives {
  const { choices, data, lifts, skills, tree, types, maxes, progress } = plan;
  const inSession = parts.flatMap((p) => p.movements).flatMap((id) => movementChoicesFind(choices, id)?.name ?? []);
  const superset = namesOf(plan, part).length > 1;
  const at = areaFilter(plan);
  if (lifts.length > 0) {
    const seeds = lifts.map((l) => l.seed);
    return renfoPlannerAlternativesForLifts(current, seeds, data.catalogue, inSession, drawn, maxes, superset, at);
  }
  return renfoPlannerAlternatives(
    current,
    skills,
    tree,
    data.catalogue,
    inSession,
    drawn,
    superset,
    types,
    maxes,
    progress,
    at,
    ofSkill(plan),
  );
}

/**
 * Gives a line the reps or the time and the load that the proposal would give this movement, in place of `old`. When its
 * prescription is not that of the old one, the reps are those of the new one, and a part of this movement alone takes its
 * sets and its rest; a superset keeps its own. The target written on the part follows, unless the athlete rewrote it.
 */
export function planReplaced(
  plan: Plan,
  part: PartForm,
  line: number,
  choice: MovementChoice,
  old: MovementChoice | null,
): PartForm {
  const { data } = plan;
  // The line still holds the old movement after a draw, the new one after a choice.
  const others = namesOf(plan, part)
    .filter((n) => n !== choice.name && n !== old?.name)
    .map((name) => ({ name, prescription: planPrescriptionOf(plan, name) }));
  const replaced = old && !old.isRest ? old.name : null;
  const prescription = planPrescriptionOf(plan, choice.name, replaced);
  const was = replaced === null ? null : { name: replaced, prescription: planPrescriptionOf(plan, replaced) };
  const { reps } = planRepsOf(plan, choice.name, prescription);
  const defaultFor = planDefaultFor(plan);

  const seed = movementCatalogueFind(data.catalogue, movementKeyOf(choice.name));
  const held = seed !== null && renfoPlannerIsHeld(seed);
  const takesReps = !held && movementChoiceTakesReps(choice);

  let form = part;
  if (was && !prescriptionEquals(was.prescription, prescription)) {
    form = withoutReps(form, line);
    if (others.length === 0) form = dosed(plan, form, prescription);
  } else if (was && planRepsOf(plan, was.name, prescription).reps !== reps) {
    form = withoutReps(form, line);
  }

  // A movement for a skill in transfer takes the practice of its kind.
  const { skills, types, progress } = plan;
  const practised = renfoPlannerPracticeOfMovement(choice.name, skills, types, progress, data.catalogue, ofSkill(plan));
  if (practised) {
    const amount = String(practised.prescription.reps);
    const time = held ? { unit: quantityCode("second"), value: amount, pair: false } : null;
    form = dosed(plan, form, practised.prescription);
    form = partFormReset(form, line, choice, takesReps ? amount : null, time, defaultFor);
    return { ...form, description: planPracticeText(plan, practised.practice, practised.prescription) };
  }

  const movement = data.movements.get(choice.id);
  if (!movement) throw new RangeError(`"${choice.name}" is not a movement`);
  const load = loadOf(plan, movement, held, prescription);
  const now = { name: choice.name, prescription };
  // The text names the movements in the order of their lines; that of the site, the one replaced last.
  const at = data.asSite ? others.length : namesOf(plan, { ...part, movements: part.movements.slice(0, line) }).length;
  const before = planTarget(plan, others.toSpliced(at, 0, was ?? now));
  const after = planTarget(plan, others.toSpliced(at, 0, now));
  form = partFormReset(form, line, choice, takesReps ? String(reps) : null, load, defaultFor);
  return { ...form, description: form.description?.replaceAll(before, () => after) ?? null };
}

const loadOf = ({ data }: Plan, movement: Movement, held: boolean, prescription: Prescription) =>
  held ? planHold(data, movement) : planLoad(data, movement, prescription);

function withoutReps(form: PartForm, line: number): PartForm {
  const aligned = partFormAlignReps(form);
  return {
    ...aligned,
    reps: aligned.reps.map((reps, i) => (i === line ? null : reps)),
    moreSets: form.moreSets.map((s) => (s.line === line ? { ...s, reps: null } : s)),
  };
}

/** Gives a part the sets and the rest of a prescription. One made of a single block of rounds is then counted in times. */
function dosed({ choices }: Plan, form: PartForm, prescription: Prescription): PartForm {
  const aligned = partFormAlignReps(form);
  const rest = form.movements.findLastIndex((id) => movementChoicesFind(choices, id)?.isRest === true);
  return {
    ...aligned,
    times: String(prescription.sets),
    ...(form.blockRounds.length === 1 ? { blockRounds: [], blockOf: [] } : {}),
    reps: aligned.reps.map((reps, i) => (i === rest ? partTextDuration(prescription.restSeconds) : reps)),
  };
}

/** The names of the movements of a part, its rests left out. */
const namesOf = ({ choices }: Plan, part: PartForm): readonly string[] =>
  part.movements.flatMap((id) => {
    const movement = movementChoicesFind(choices, id);
    return movement && !movement.isRest ? [movement.name] : [];
  });
