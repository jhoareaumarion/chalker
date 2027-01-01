import { type Athlete, athleteDefaultFor } from "./athlete";
import { Decimal } from "./decimal";
import { frenchNumber } from "./french";
import { type LiftStartMax, liftStartMaxIsRecord, liftStartOf } from "./lift-start";
import type { ProgressionReason } from "./load-progression";
import { type Movement, movementIsSeeded, movementKeyOf } from "./movement";
import { movementCatalogueFind, type SeedMovement } from "./movement-catalogue";
import { movementCatalogueOfSkill } from "./movement-catalogue-rules";
import type { MovementChoice, MovementChoices } from "./movement-choices";
import { partTextDuration } from "./part-text";
import { type TrainingArea, trainingAreaAllows } from "./place-catalogue";
import { type PlanData, planBarbellKg, planHold, planLoad, planMaxes, planMaxReps, planNext } from "./plan-loads";
import type { PlanRegression, PlanText } from "./plan-text";
import type { PrAttempt } from "./pr-attempts";
import { quantityCode } from "./quantity";
import {
  PRESCRIPTION_BASE,
  PRESCRIPTION_DROP_LIFT,
  PRESCRIPTION_POWER,
  PRESCRIPTION_STRENGTH,
  type Prescription,
  prescriptionEquals,
  RENFO_PLANNER_HOLD_SECONDS,
  RENFO_PLANNER_LIFT_WARMUP_REST_SECONDS,
  RENFO_PLANNER_MAX_HOLD_SECONDS,
  RENFO_PLANNER_WARMUP_SECONDS,
} from "./renfo-planner";
import {
  type AreaFilter,
  type LiftMaxes,
  type LiftPart,
  type Practice,
  RENFO_PLANNER_LIFT_CAP_MINUTES,
  type RenfoPart,
  type RenfoTypes,
  renfoPlannerChoose,
  renfoPlannerChooseLifts,
  renfoPlannerFor,
  renfoPlannerForLifts,
  renfoPlannerIsHeld,
  renfoPlannerLiftPartOf,
  renfoPlannerPrescriptionOf,
  renfoPlannerTypeOf,
  renfoPlannerTypes,
  renfoPlannerWarmupSets,
  renfoProposalMovements,
} from "./renfo-planner-rules";
import type { LiftSets } from "./session";
import {
  type DefaultFor,
  newLineSetForm,
  newPartForm,
  newQuantityForm,
  newSetForm,
  type PartForm,
  partFormOneQuantityPerLine,
  type QuantityForm,
} from "./session-form";
import { sessionRunSteps } from "./session-run-steps";
import type { Skill, SkillCatalogue } from "./skill-catalogue";
import { type SkillProgress, skillProgressLevelOf } from "./skill-progress";
import { warmupMovementsFor } from "./warmup-movements";

// Pages/Sessions/Plan.cshtml.cs: the Renfo proposed for chosen skills (ADR 0029), or for one or two lifts whose PR the
// athlete wants to raise (ADR 0046), as the parts of the form of a session. Nothing of it is saved. The change of a
// movement is in plan-draw.ts.

const WARMUP_GENERAL_MINUTES = 4;

const WARMUP_REPS = 10;

/** ADR 0074, in the app only. */
const WARMUP_MAX_SETS = 3;

/** Movements that are not in the tree, by the key of the skill they ask for: they are harder than it. */
const WARMUP_ASKS_FOR: Readonly<Record<string, string>> = { "Cossack squat": "walking-lunge" };

/** What a proposal is made from. */
export interface PlanSetup {
  readonly data: PlanData;
  /** The choices made of `data.movements`. */
  readonly choices: MovementChoices;
  readonly tree: SkillCatalogue;
  /** What the athlete has done of each skill: one in transfer is practised itself once a rep is done. */
  readonly progress: SkillProgress;
  readonly athlete: Pick<
    Athlete,
    "barKg" | "sex" | "partRestSeconds" | "defaultBoxCm" | "defaultDumbbellKg" | "defaultKettlebellKg"
  >;
  /** The setting of the site, on by default: without it no warm-up is proposed nor marked. */
  readonly warmupEnabled: boolean;
  readonly text: PlanText;
}

/** A chosen lift: the 1RM it starts from, its Force part, and the same as the chart and the tiles read it. */
export interface PlanLift {
  readonly lift: Movement;
  readonly seed: SeedMovement;
  readonly max: LiftStartMax;
  readonly part: LiftPart;
  readonly attempt: PrAttempt;
}

/** An accepted choice, for skills or for lifts: the other list is empty. `planForSkills` or `planForLifts` makes one. */
export interface Plan extends PlanSetup {
  readonly skills: readonly Skill[];
  readonly lifts: readonly PlanLift[];
  /** Null filters nothing. */
  readonly area: TrainingArea | null;
  /** `planMaxes` of the athlete. */
  readonly maxes: LiftMaxes;
  /** The type of each skill: the one asked for when it can be, else the one proposed. Never stored. */
  readonly types: RenfoTypes;
  readonly proposedTypes: RenfoTypes;
}

export interface PlanProposal {
  readonly parts: readonly PartForm[];
  /** Null when nothing of what the skills need can be done in the area: there are no parts either. */
  readonly summary: PlanSummary | null;
  /** `planWhy` of the movements that have one, by their name. */
  readonly whys: ReadonlyMap<string, string>;
}

/** The estimate of a proposal as made, not of what the athlete changed since. */
export interface PlanSummary {
  readonly minutes: number;
  readonly warmupMinutes: number;
  readonly movements: number;
}

/** A plan for the skills of these keys; null when they cannot be planned together. `asked` has types by skill. */
export function planForSkills(
  setup: PlanSetup,
  keys: readonly string[],
  asked: Readonly<Record<string, string>>,
  area: TrainingArea | null,
): Plan | null {
  const { data, progress, tree } = setup;
  const skills = renfoPlannerChoose(keys, tree, progress);
  if (!skills) return null;
  const maxes = planMaxes(data);
  return {
    ...setup,
    skills,
    lifts: [],
    area,
    maxes,
    types: renfoPlannerTypes(skills, progress, data.catalogue, maxes, asked),
    proposedTypes: renfoPlannerTypes(skills, progress, data.catalogue, maxes),
  };
}

/** A plan for the lifts of these ids, in their order; null unless they are one or two that have a Renfo and fit the area. */
export function planForLifts(setup: PlanSetup, ids: readonly string[], area: TrainingArea | null): Plan | null {
  const { data, athlete } = setup;
  const lifts = [...data.movements.values()].filter((m) => m.isLift);
  const chosen = ids.map((id) => lifts.find((m) => m.id === id && movementIsSeeded(m)));
  if (!chosen.every((m) => m !== undefined)) return null;
  const seeds = renfoPlannerChooseLifts(
    chosen.map((m) => m.name),
    data.catalogue,
  );
  if (!seeds || (area && !seeds.every((s) => trainingAreaAllows(area, s)))) return null;
  const picks = chosen.flatMap((lift, i): PlanLift[] => {
    const seed = seeds[i];
    const max = liftStartOf(lift, lifts, data.records, data.catalogue, data.today, athlete.sex);
    if (!seed || !max) throw new RangeError(`"${lift.name}" has nothing to start from`);
    const part = renfoPlannerLiftPartOf(seed, max.loadKg, Decimal.of(athlete.barKg));
    return [{ lift, seed, max, part, attempt: attemptOf(part, max) }];
  });
  return { ...setup, skills: [], lifts: picks, area, maxes: planMaxes(data), types: {}, proposedTypes: {} };
}

/** The Force part of a lift, each set followed by its rest, against its 1RM. No target: a Renfo does not attempt the PR. */
function attemptOf({ sets, prescription }: LiftPart, max: LiftStartMax): PrAttempt {
  return {
    basis: max.kind === "base" ? "start" : liftStartMaxIsRecord(max) ? "record" : "estimate",
    reps: prescription.reps,
    drop: prescriptionEquals(prescription, PRESCRIPTION_DROP_LIFT),
    sets: sets.map(({ reps, loadKg, isWarmup }, i) => ({
      reps,
      loadKg,
      kind: isWarmup ? "warmup" : "attempt",
      restSeconds:
        i === sets.length - 1 ? 0 : isWarmup ? RENFO_PLANNER_LIFT_WARMUP_REST_SECONDS : prescription.restSeconds,
    })),
    referenceKg: max.loadKg,
    targetKg: null,
    pr: null,
    estimate: null,
    max: null,
  };
}

/**
 * A chosen lift once the athlete changed the sets of its part; `changed` when its working sets are no longer those
 * proposed. Null for a part that is not the one of a chosen lift.
 */
export function planLiftChanged(plan: Plan, part: LiftSets): (PlanLift & { readonly changed: boolean }) | null {
  const [id] = part.sets.map((s) => s.movementId);
  const pick = plan.lifts.find((l) => l.lift.id === id);
  if (!pick || part.sets.some((s) => s.movementId !== id)) return null;
  const working = pick.part.sets.filter((s) => !s.isWarmup);
  // Without the marks, the sets lighter than the working sets proposed are the warm-up.
  const isWarmup = (loadKg: Decimal) => working.every((s) => loadKg.lessThan(s.loadKg));
  const sets = part.sets
    .toSorted((a, b) => a.position - b.position)
    .map((s) => ({ reps: s.reps, loadKg: s.loadKg, isWarmup: plan.warmupEnabled ? s.isWarmup : isWarmup(s.loadKg) }));
  const now = sets.filter((s) => !s.isWarmup);
  const same =
    now.length === working.length &&
    now.every((s, i) => s.reps === working[i]?.reps && s.loadKg.equals(working[i].loadKg));
  const changed = { ...pick.part, sets };
  return { ...pick, part: changed, attempt: attemptOf(changed, pick.max), changed: !same };
}

/** What to choose rather than the second of two lifts that interfere: one of the other half of the body, when it helps. */
export function planLiftsAdvice(first: SeedMovement, second: SeedMovement): "upper" | "lower" | null {
  const lower = ["squat", "deadlift"];
  if ([first, second].every((l) => l.family !== null && lower.includes(l.family))) return "upper";
  return first.family === "press" && second.family === "press" ? "lower" : null;
}

/** The proposal as the form opens on it: a warm-up, the Force part of each lift, then the Renfo parts. */
export function planPropose(plan: Plan): PlanProposal {
  const { data, choices, progress, athlete, skills, lifts, maxes, text } = plan;
  const warmupSeconds = plan.warmupEnabled ? RENFO_PLANNER_WARMUP_SECONDS : 0;
  const at = areaFilter(plan);
  const rest = athlete.partRestSeconds;
  const proposal =
    lifts.length > 0
      ? renfoPlannerForLifts(
          lifts.map((l) => l.seed),
          data.catalogue,
          maxes,
          Object.fromEntries(lifts.map((l) => [l.lift.nameKey, l.max.loadKg])),
          Decimal.of(athlete.barKg),
          warmupSeconds,
          rest,
          at,
        )
      : renfoPlannerFor(
          skills,
          data.catalogue,
          warmupSeconds,
          rest,
          plan.types,
          maxes,
          progress,
          at,
          ofSkill(plan),
          data.asSite,
        );
  if (lifts.length === 0 && at && proposal.blocks.length === 0) return { parts: [], summary: null, whys: new Map() };

  let supersets = 0;
  const parts = [
    ...(plan.warmupEnabled
      ? [planWarmupPart(plan, principalMuscles(plan, renfoProposalMovements(proposal)), plan.area)]
      : []),
    ...proposal.lifts.map((lift) => forcePart(plan, lift)),
    ...proposal.blocks.map((block) => {
      if (block.practice) return practicePart(plan, block, block.practice);
      const target = planTarget(
        plan,
        block.movements.map((name) => ({ name, prescription: block.prescription })),
      );
      const superset = block.movements.length > 1;
      return blockPart(
        plan,
        block,
        superset ? text("Plan.Part.Superset", String.fromCharCode(65 + supersets++), target) : target,
      );
    }),
  ];
  return {
    parts: parts.map((part) => partFormOneQuantityPerLine(part, choices, planDefaultFor(plan))),
    summary: {
      minutes: Math.ceil((proposal.seconds + warmupSeconds) / 60),
      warmupMinutes: Math.trunc(warmupSeconds / 60),
      movements: renfoProposalMovements(proposal).length,
    },
    whys: new Map(
      proposal.blocks.flatMap(({ practice, movements, prescription }) =>
        movements.flatMap((name) => {
          const why = practice ? null : planWhy(plan, name, prescription);
          return why === null ? [] : [[name, why] as const];
        }),
      ),
    ),
  };
}

/** The value a standard quantity starts with: the athlete's. */
export const planDefaultFor = ({ athlete }: Pick<PlanSetup, "athlete">): DefaultFor => {
  return (kind) => athleteDefaultFor(athlete as Athlete, kind);
};

/** What the area allows, with the barbell loads the proposal would give; null without an area. */
export const areaFilter = ({ area, data }: Plan): AreaFilter | null =>
  area && { area, barbellKg: (movement, prescription) => planBarbellKg(data, movement, prescription) };

/** `MovementCatalogue.OfSkill` in the catalogue of a plan. */
export const ofSkill =
  ({ data }: Plan) =>
  (skill: Skill) =>
    movementCatalogueOfSkill(data.catalogue, skill);

function forcePart({ lifts, warmupEnabled }: Plan, { lift, sets }: LiftPart): PartForm {
  const pick = lifts.find((l) => l.seed.name === lift);
  return newPartForm({
    type: "strength",
    lifts: [pick?.lift.id ?? null],
    forceCapMin: String(RENFO_PLANNER_LIFT_CAP_MINUTES),
    sets: sets.map((set) =>
      newSetForm({
        reps: String(set.reps),
        load: frenchNumber(set.loadKg, "0.##"),
        warmup: warmupEnabled && set.isWarmup,
      }),
    ),
  });
}

/** The movements of a part, each with its reps or its time and its load, then their rest. */
function blockPart(plan: Plan, { movements, prescription }: RenfoPart, description: string): PartForm {
  const { data, choices } = plan;
  const found = movements.map((name) => ({
    movement: movementNamed(plan, name),
    held: isHeld(plan, name),
    reps: planRepsOf(plan, name, prescription).reps,
  }));
  return newPartForm({
    type: "accessory",
    times: String(prescription.sets),
    description,
    movements: [...found.map(({ movement }) => movement.id), restOf(choices).id],
    reps: [...found.map(({ held, reps }) => (held ? null : String(reps))), partTextDuration(prescription.restSeconds)],
    qty: found.flatMap(({ movement, held }, line) => {
      const load = held ? planHold(data, movement) : planLoad(data, movement, prescription);
      return load ? [newQuantityForm(line, load)] : [];
    }),
  });
}

/** The practice of a skill in transfer: the skill or its regression alone, without a load. */
function practicePart(plan: Plan, { movements, prescription }: RenfoPart, practice: Practice): PartForm {
  const [name = ""] = movements;
  const held = isHeld(plan, name);
  const amount = String(prescription.reps);
  return newPartForm({
    type: "accessory",
    times: String(prescription.sets),
    description: planPracticeText(plan, practice, prescription),
    movements: [movementNamed(plan, name).id, restOf(plan.choices).id],
    reps: [held ? null : amount, partTextDuration(prescription.restSeconds)],
    qty: held ? [newQuantityForm(0, { unit: quantityCode("second"), value: amount })] : [],
  });
}

/** What a practice says: the type, the amount to aim for, and the instruction of its regression. */
export function planPracticeText({ text }: Plan, { kind, instruction }: Practice, prescription: Prescription): string {
  const [reps, least, most] = [prescription.reps, prescription.minReps, prescription.maxReps].map(String) as [
    string,
    string,
    string,
  ];
  const target = {
    skill: () => text("Plan.Part.Practice.Half", reps),
    rope: () => text("Plan.Part.Practice.Half", reps),
    hold: () => text("Plan.Part.Practice.HalfSeconds", reps),
    negative: () => text("Plan.Part.Practice.Negative", least, most),
    shortHold: () => text("Plan.Part.Practice.ShortHold", least, most),
    drill: () => text("Plan.Part.Practice.Reps", least, most),
    easier: () => text("Plan.Part.Practice.Easier", least, most),
  }[kind]();
  // The seed holds no other instruction than those that have a text.
  const version =
    instruction === null
      ? ""
      : ` ${text("Plan.Part.Practice.Instruction", text(`Plan.Regression.${instruction as PlanRegression}`))}`;
  return text("Plan.Part.Target", text("Plan.Part.Type.Transfer"), target + version);
}

/**
 * A general movement for some minutes, then sets of the movements that work these muscles, those of a Renfo or of the
 * lifts of a PR session (ADR 0077). Those of the skill tree are there once their skill is achieved, at half of its goal
 * (ADR 0074).
 */
export function planWarmupPart(plan: PlanSetup, muscles: readonly string[], area: TrainingArea | null): PartForm {
  const { data, choices, text, progress } = plan;
  const { asSite } = data;
  const unlocked = (movement: SeedMovement) => {
    const key = WARMUP_ASKS_FOR[movement.name] ?? skillOf(plan, movement)?.key;
    return key === undefined || progress.achieved.has(key);
  };
  const names = warmupMovementsFor(muscles, data.catalogue, area, asSite ? undefined : unlocked);
  const planned = renfoPlannerWarmupSets(names.length - 1);
  const sets = asSite ? planned : Math.min(planned, WARMUP_MAX_SETS);
  const amountOf = (name: string, usual: number) => {
    const goal = asSite ? null : skillOf(plan, seedOf(plan, name))?.goal;
    return String(goal ? Math.ceil(goal.amount / 2) : usual);
  };
  const lines = names.map((name, line): { reps: string | null; quantity: Partial<QuantityForm> | null } => {
    if (line === 0) {
      return { reps: null, quantity: { unit: quantityCode("minute"), value: String(WARMUP_GENERAL_MINUTES) } };
    }
    return isHeld(plan, name)
      ? { reps: null, quantity: { unit: quantityCode("second"), value: amountOf(name, RENFO_PLANNER_HOLD_SECONDS) } }
      : { reps: amountOf(name, WARMUP_REPS), quantity: null };
  });
  return newPartForm({
    type: "accessory",
    warmup: true,
    description: text("Plan.Part.Warmup"),
    movements: names.map((name) => choiceNamed(choices, name).id),
    reps: lines.map((l) => l.reps),
    qty: lines.flatMap(({ quantity }, line) => (quantity ? [newQuantityForm(line, quantity)] : [])),
    moreSets: lines.flatMap(({ reps, quantity }, line) =>
      line === 0 ? [] : Array.from({ length: sets - 1 }, () => newLineSetForm(line, { reps, ...quantity })),
    ),
  });
}

const principalMuscles = (plan: Plan, names: readonly string[]) => [
  ...new Set(names.flatMap((name) => seedOf(plan, name).muscles.principal)),
];

/** The skill that a movement is, if any. */
const skillOf = ({ data, tree }: PlanSetup, movement: SeedMovement) =>
  tree.all.find((s) => movementCatalogueOfSkill(data.catalogue, s) === movement);

/** The reps of a line: those filled in, and the target, whose bottom is never over them. */
export interface PlannedReps {
  readonly reps: number;
  readonly minReps: number;
  readonly maxReps: number;
  /** They follow the athlete's best, not the prescription. */
  readonly byBest: boolean;
  /** What changed since the last time; null the first time. A hold only says that its load waits. */
  readonly reason: ProgressionReason | null;
}

/**
 * The reps of a movement proposed with this prescription. The first time, they are those of the prescription, 3 in
 * strength, or follow the athlete's best (ADR 0073); then they follow the last time (ADR 0075). The site only has those
 * of the prescription.
 */
export function planRepsOf(plan: Plan, name: string, prescription: Prescription): PlannedReps {
  const { data } = plan;
  const { reps, minReps, maxReps } = prescription;
  const usual = { reps, minReps, maxReps, byBest: false, reason: null };
  if (data.asSite || prescriptionEquals(prescription, PRESCRIPTION_POWER)) return usual;

  const { load, progression, waitDays } = planNext(data, movementNamed(plan, name), prescription);
  const most = planMaxReps(data, movementNamed(plan, name), prescription, load, planDefaultFor(plan));
  const best = prescriptionEquals(prescription, PRESCRIPTION_BASE) ? bestOf(plan, name) : null;
  // A weight added to such a movement has its reps follow it.
  const byBest = best !== null && best < minReps && load === null;
  const first = byBest ? Math.max(1, Math.ceil(best / 2)) : minReps;
  if (!progression) {
    const reason = waitDays === null ? null : ({ why: "wait", days: waitDays } as const);
    // Three reps are enough to aim at for the first ones ever.
    return { reps: first, minReps: first, maxReps: best === 0 ? 3 : most, byBest, reason };
  }
  const next = load === null ? Math.max(progression.reps, first) : progression.reps;
  return {
    reps: next,
    minReps: Math.min(minReps, next),
    maxReps: most,
    byBest: byBest && next < minReps,
    reason: next > progression.reps ? raised(progression.reason, next - progression.reps) : progression.reason,
  };
}

/** The athlete's best asks for more reps than the last time does: it is no longer as the last time. */
const raised = (reason: ProgressionReason, by: number): ProgressionReason | null =>
  reason.why === "reps" ? { ...reason, more: reason.more + by } : null;

/** Why a movement has its reps and its load, in one line: what changed since the last time. Null the first time. */
export function planWhy(plan: Plan, name: string, prescription: Prescription): string | null {
  const { text } = plan;
  const { reason } = planRepsOf(plan, name, prescription);
  const kg = (load: Decimal) => frenchNumber(load, "0.##");
  switch (reason?.why) {
    case undefined:
      return null;
    case "reps":
      return text(reason.more === 1 ? "Plan.Why.Reps.One" : "Plan.Why.Reps", String(reason.more));
    case "up":
      return text("Plan.Why.Up", kg(reason.moreKg), String(reason.reps));
    case "down":
      return text("Plan.Why.Down", kg(reason.lessKg));
    case "reserve":
      return text(reason.reserve === 0 ? "Plan.Why.Reserve.0" : "Plan.Why.Reserve.1");
    case "wait":
      return text(reason.days === 1 ? "Plan.Why.Wait.One" : "Plan.Why.Wait", String(reason.days));
    case "top":
      return text("Plan.Why.Top", String(reason.reps));
    case "short":
      return text("Plan.Why.Short");
    case "missed":
      return text("Plan.Why.Missed");
    case "several":
      return text("Plan.Why.Several");
  }
}

/**
 * The most reps known of a movement: its level as a skill, or a set of it done in a Renfo from a plan. 0 when none was
 * done; null for a movement that has a load, is held, or is not a skill counted in reps.
 */
function bestOf(plan: Plan, name: string): number | null {
  const { data, progress } = plan;
  const seed = movementCatalogueFind(data.catalogue, movementKeyOf(name));
  if (!seed || seed.isLift || seed.unit === "kg" || renfoPlannerIsHeld(seed)) return null;
  const skill = skillOf(plan, seed);
  if (skill?.goal?.unit !== "reps" && skill?.goal?.unit !== "repsPerLeg") return null;
  const { id } = movementNamed(plan, name);
  const done = data.history
    .flatMap((session) => sessionRunSteps(session, data.movements))
    .filter((s) => s.movementId === id && s.part.type === "accessory" && !s.part.isWarmup && !s.line?.isWarmup)
    .map((s) => s.reps ?? 0);
  return Math.max(skillProgressLevelOf(progress, skill) ?? 0, ...done);
}

/** What a part of these movements says: the names of their prescriptions, then the reps and the time to aim for. */
export function planTarget(
  plan: Plan,
  lines: readonly { readonly name: string; readonly prescription: Prescription }[],
): string {
  const { text, data } = plan;
  const isTimed = (name: string) => {
    const seed = movementCatalogueFind(data.catalogue, movementKeyOf(name));
    return seed !== null && renfoPlannerIsHeld(seed);
  };
  const names = distinct(lines.map((l) => l.prescription)).map((p) => {
    if (prescriptionEquals(p, PRESCRIPTION_POWER)) return text("Plan.Part.Type.Power");
    return text(prescriptionEquals(p, PRESCRIPTION_STRENGTH) ? "Plan.Part.Type.Strength" : "Plan.Part.Type.Base");
  });
  const counted = lines
    .filter((l) => !isTimed(l.name))
    .map((l) => ({ ...l, own: planRepsOf(plan, l.name, l.prescription) }));
  const usual = counted.filter((l) => !l.own.byBest);
  // One with a target of its own (ADR 0075) is named, unless all those of its prescription have the same.
  const isOwn = ({ own, prescription }: (typeof usual)[number]) =>
    own.maxReps !== prescription.maxReps || own.minReps !== prescription.minReps;
  const isAlike = (l: (typeof usual)[number]) =>
    usual.every(
      (o) =>
        !prescriptionEquals(o.prescription, l.prescription) ||
        (o.own.minReps === l.own.minReps && o.own.maxReps === l.own.maxReps),
    );
  const near = usual.filter((l) => !isOwn(l) || isAlike(l));
  const reps = [
    ...near
      .filter((l, i) => near.findIndex((o) => prescriptionEquals(o.prescription, l.prescription)) === i)
      .map(({ prescription, own }) =>
        prescriptionEquals(prescription, PRESCRIPTION_POWER)
          ? text("Plan.Part.Power", String(prescription.reps))
          : text("Plan.Part.Reps", String(own.minReps), String(own.maxReps)),
      ),
    ...usual
      .filter((l) => !near.includes(l))
      .map(({ name, own, prescription }) => {
        // Its next load is far, or its last step was a large one.
        const isFar = own.maxReps !== prescription.maxReps;
        return text(
          isFar ? "Plan.Part.Reps.Far" : "Plan.Part.Reps.Own",
          name,
          String(own.minReps),
          String(own.maxReps),
        );
      }),
    ...counted
      .filter((l) => l.own.byBest)
      .map(({ name, own }) => text("Plan.Part.Reps.Best", name, String(own.minReps), String(own.maxReps))),
  ];
  const hold = lines.some((l) => isTimed(l.name))
    ? [text("Plan.Part.Hold", String(RENFO_PLANNER_HOLD_SECONDS), String(RENFO_PLANNER_MAX_HOLD_SECONDS))]
    : [];
  return text("Plan.Part.Target", names.join(" + "), [...reps, ...hold].join(" "));
}

const distinct = (prescriptions: readonly Prescription[]) =>
  prescriptions.filter((p, i) => prescriptions.findIndex((other) => prescriptionEquals(other, p)) === i);

/**
 * The prescription of a movement, from the type it works for among the chosen skills; one that no chosen skill lists
 * works for the type of the movement it replaces. For lifts every movement works for strength. Base for one that the
 * catalogue does not hold.
 */
export function planPrescriptionOf(plan: Plan, name: string, replaced: string | null = null): Prescription {
  const seed = movementCatalogueFind(plan.data.catalogue, movementKeyOf(name));
  if (!seed) return PRESCRIPTION_BASE;
  const type = plan.lifts.length > 0 ? "strength" : renfoPlannerTypeOf(name, plan.skills, plan.types, replaced);
  return renfoPlannerPrescriptionOf(seed, type, plan.maxes);
}

/** The movement of the catalogue with this name. */
export function choiceNamed(choices: MovementChoices, name: string): MovementChoice {
  const key = movementKeyOf(name);
  const found = choices.all.find((m) => movementKeyOf(m.name) === key);
  if (!found) throw new RangeError(`"${name}" is not a movement`);
  return found;
}

function movementNamed({ data }: Plan, name: string): Movement {
  const key = movementKeyOf(name);
  const found = [...data.movements.values()].find((m) => m.nameKey === key);
  if (!found) throw new RangeError(`"${name}" is not a movement`);
  return found;
}

function restOf(choices: MovementChoices): MovementChoice {
  const rest = choices.all.find((m) => m.isRest);
  if (!rest) throw new RangeError("No movement is a rest");
  return rest;
}

function seedOf({ data }: PlanSetup, name: string): SeedMovement {
  const seed = movementCatalogueFind(data.catalogue, movementKeyOf(name));
  if (!seed) throw new RangeError(`"${name}" is not in the seed`);
  return seed;
}

const isHeld = (plan: PlanSetup, name: string) => renfoPlannerIsHeld(seedOf(plan, name));
