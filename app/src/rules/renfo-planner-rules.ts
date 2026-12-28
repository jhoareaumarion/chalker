import { Decimal } from "./decimal";
import { loadStepsRoundBarbell } from "./load-steps";
import { movementKeyOf } from "./movement";
import {
  type MovementCatalogue,
  movementCatalogueFind,
  type SeedMovement,
  seedMovementGesture,
} from "./movement-catalogue";
import { movementCatalogueOfSkill } from "./movement-catalogue-rules";
import { type TrainingArea, trainingAreaAllows } from "./place-catalogue";
import {
  PRESCRIPTION_BASE,
  PRESCRIPTION_DROP_LIFT,
  PRESCRIPTION_LIFT,
  PRESCRIPTION_POWER,
  PRESCRIPTION_STRENGTH,
  type Prescription,
  prescriptionEquals,
  RENFO_PLANNER_LIFT_WARMUP_REST_SECONDS,
  RENFO_PLANNER_SET_SECONDS,
  RENFO_PLANNER_SETUP_SECONDS,
  RENFO_PLANNER_WARMUP_SECONDS,
  renfoPlannerIsHeldInEachHand,
} from "./renfo-planner";
import {
  type Skill,
  type SkillCatalogue,
  type SkillRegression,
  type SkillSupport,
  type Skillset,
  skillFull,
} from "./skill-catalogue";
import { type SkillProgress, skillProgressLevelOf, skillProgressStateOf } from "./skill-progress";
import { type StandardKind, standardsFor, standardsValues } from "./standards";

// RenfoPlanner.cs: the planner. Its prescriptions, and the constants that others use, are in renfo-planner.ts.

/** What a chosen skill is worked for. It is proposed from the athlete's progress, and never stored. */
export type RenfoType = "base" | "strength" | "transfer";

/** The type of each chosen skill, by its key; a skill that is not there is in base. */
export type RenfoTypes = Readonly<Record<string, RenfoType>>;

/** The 1RM in kg, recorded or estimated, by the name key of the lift. */
export type LiftMaxes = Readonly<Record<string, Decimal>>;

/** What a practice of a skill is: it sets its prescription. */
export type PracticeKind =
  /** The skill itself, in reps. */
  | "skill"
  /** The skill itself, in seconds or metres. */
  | "hold"
  | "rope"
  | "negative"
  /** A regression that is held. */
  | "shortHold"
  /** An assisted or easier version. */
  | "easier"
  | "drill";

/** The practice of a skill in transfer; `instruction` is that of a regression done differently. */
export interface Practice {
  readonly skillKey: string;
  readonly kind: PracticeKind;
  readonly instruction: string | null;
}

/** A practice, with the name of its movement. */
export interface PlannedPractice {
  readonly movement: string;
  readonly practice: Practice;
  readonly prescription: Prescription;
}

/** A part of a proposal: one movement, or two in a superset, by name. */
export interface RenfoPart {
  readonly movements: readonly string[];
  readonly prescription: Prescription;
  /** Only for the practice of a skill in transfer, always alone in its part. */
  readonly practice: Practice | null;
}

export interface LiftSet {
  readonly reps: number;
  readonly loadKg: Decimal;
  readonly isWarmup: boolean;
}

/** The Force part that a Renfo for a PR opens with: its warm-up sets, then its working sets. */
export interface LiftPart {
  readonly lift: string;
  /** What the loads come from: a record, an estimate or a starting base. */
  readonly oneRepMaxKg: Decimal;
  readonly prescription: Prescription;
  readonly sets: readonly LiftSet[];
}

export interface RenfoProposal {
  readonly blocks: readonly RenfoPart[];
  /** The estimated length, the Force parts included, the warm-up not. */
  readonly seconds: number;
  /** Done before the blocks; empty for skills. */
  readonly lifts: readonly LiftPart[];
}

/** The names of the movements of a proposal, in order. */
export const renfoProposalMovements = (proposal: RenfoProposal): readonly string[] => [
  ...proposal.lifts.map((l) => l.lift),
  ...proposal.blocks.flatMap((b) => b.movements),
];

/** How the load of a dumbbell or a kettlebell comes from the 1RM of a lift: `share` is for one bell. */
export interface BellReference {
  readonly lift: string;
  readonly share: Decimal;
  /** A bell in each hand. */
  readonly pair: boolean;
}

/** Where a Renfo is done, and the barbell load a movement would have, which the area may cap: null without one. */
export interface AreaFilter {
  readonly area: TrainingArea;
  readonly barbellKg: (movement: SeedMovement, prescription: Prescription) => Decimal | null;
}

export const areaFilterAllows = (at: AreaFilter, movement: SeedMovement, prescription: Prescription) =>
  trainingAreaAllows(at.area, movement, at.barbellKg(movement, prescription));

/** `MovementCatalogue.OfSkill`: the movement of a skill, null when it has none. */
export type MovementOfSkill = (skill: Skill) => SeedMovement | null;

/** What a draw offers. `restarted` when every movement had been drawn already. */
export interface RenfoAlternatives {
  readonly names: readonly string[];
  readonly restarted: boolean;
}

export const RENFO_PLANNER_MAX_SKILLSETS = 2;
export const RENFO_PLANNER_MAX_SKILLS_PER_SKILLSET = 2;
export const RENFO_PLANNER_MAX_MOVEMENTS = 6;
export const RENFO_PLANNER_MAX_LIFTS = 2;

/** The cap of the Force part of a lift. */
export const RENFO_PLANNER_LIFT_CAP_MINUTES = 20;

/** The movements that a skill in transfer adds to its practice. */
export const RENFO_PLANNER_MAX_LOADED_IN_TRANSFER = 2;

/** The parts of a proposal. */
export const RENFO_PLANNER_MAX_BLOCKS = 3;

/** The parts in which a muscle is principal. */
export const RENFO_PLANNER_MAX_BLOCKS_PER_MUSCLE = 2;

/** An hour with the warm-up, as long as a movement can be spared. */
export const RENFO_PLANNER_MAX_SECONDS = 3600;

/** The warm-up sets of a lift: reps, and share of the 1RM. */
const LIFT_WARMUP = [
  { reps: 5, share: Decimal.of("0.5") },
  { reps: 3, share: Decimal.of("0.7") },
];

const LIFT_STEP_KG = Decimal.of("2.5");
const EMPTY_BAR_KG = Decimal.of(20);

/** How far under the lightest bell a load may be and still start with it. */
const LIGHTEST_MARGIN_KG = Decimal.of(2);

const bell = (lift: string, share: string, pair = false): BellReference => ({ lift, share: Decimal.of(share), pair });
const barbell = (lift: string, share: string) => ({ lift, share: Decimal.of(share) });

/** By dumbbell or kettlebell movement, the lift its load comes from. One that is not here gets no load. */
export const RENFO_PLANNER_BELL_REFERENCES: Readonly<Record<string, BellReference>> = {
  "Bicep curl": bell("Strict press", "0.33", true),
  "DB Bench press": bell("Bench press", "0.40", true),
  "DB Bulgarian split squat": bell("Back squat", "0.25", true),
  "DB Cyclist goblet squat": bell("Front squat", "0.40"),
  "DB Goblet squat": bell("Front squat", "0.40"),
  "DB Overhead triceps extension": bell("Bench press", "0.30"),
  "DB Pullover": bell("Bench press", "0.30"),
  "DB Row": bell("Bench press", "0.45"),
  "DB Single-leg Romanian deadlift": bell("Romanian deadlift", "0.30"),
  "DB Step-down": bell("Back squat", "0.20"),
  "DB Strict press": bell("Strict press", "0.45", true),
  "Farmer carry": bell("Deadlift", "0.45", true),
  "KB Goblet squat": bell("Front squat", "0.40"),
  "KB Row": bell("Bench press", "0.45"),
  "KB Strict press": bell("Strict press", "0.45", true),
  "Wrist curl": bell("Deadlift", "0.10"),
};

/** By barbell movement that is not a lift, the lift its load comes from and its share of that 1RM. */
export const RENFO_PLANNER_BARBELL_REFERENCES: Readonly<
  Record<string, { readonly lift: string; readonly share: Decimal }>
> = {
  "Barbell row": barbell("Bench press", "0.85"),
  "Clean pull": barbell("Clean", "0.90"),
  "Close-grip bench press": barbell("Bench press", "0.95"),
  "Front rack hold": barbell("Front squat", "1"),
  "Front rack lunge": barbell("Front squat", "0.65"),
  "Incline bench press": barbell("Bench press", "0.75"),
  "Jerk dip squat": barbell("Push jerk", "1.05"),
  "Overhead hold": barbell("Strict press", "1"),
  "Overhead shrug": barbell("Strict press", "0.90"),
  "Pendlay row": barbell("Bench press", "0.85"),
  "Pin press": barbell("Bench press", "1"),
  "Snatch balance": barbell("Snatch", "0.90"),
  "Snatch pull": barbell("Snatch", "0.90"),
};

/** By loaded hold, the lift that its reference lift is estimated from when it has no 1RM, and the ratio. */
export const RENFO_PLANNER_HOLD_ESTIMATES: Readonly<
  Record<string, { readonly from: string; readonly ratio: Decimal }>
> = {
  "Front rack hold": { from: "Back squat", ratio: Decimal.of("0.82") },
};

/** Proposed in base whatever the progress. */
const ROPE_SKILLS = [
  "single-under",
  "double-under",
  "triple-under",
  "crossover-single-under",
  "double-under-crossover",
];

const NO_TRANSFER_SKILLSET = "cardio";

const DRILLS = ["Kip swing", "Jump without rope", "Handstand shoulder tap", "Box pike walk"];

/** Held for time: in seconds, or the carry, whose line takes its load. */
export const renfoPlannerIsHeld = (movement: SeedMovement) =>
  movement.unit === "second" || renfoPlannerIsHeldInEachHand(movement.name);

/** What a movement is proposed with when it works for a type. */
export function renfoPlannerPrescriptionOf(
  movement: SeedMovement,
  type: RenfoType = "base",
  maxes: LiftMaxes = {},
): Prescription {
  if (movement.power) return PRESCRIPTION_POWER;
  return type !== "base" && renfoPlannerCanTakeStrength(movement, maxes) ? PRESCRIPTION_STRENGTH : PRESCRIPTION_BASE;
}

/**
 * Whether a movement can take the strength prescription: no mark, not held, and a load from a 1RM, which for a bell is
 * not over the heaviest.
 */
export function renfoPlannerCanTakeStrength(movement: SeedMovement, maxes: LiftMaxes): boolean {
  if (movement.power || movement.isolation || renfoPlannerIsHeld(movement)) return false;
  if (movement.isLift) return maxOf(maxes, movement.name) !== null;

  const onBarbell = own(RENFO_PLANNER_BARBELL_REFERENCES, movement.name);
  if (onBarbell) return maxOf(maxes, onBarbell.lift) !== null;

  const reference = own(RENFO_PLANNER_BELL_REFERENCES, movement.name);
  const kind = standardsFor(movement.implements, "kg");
  const max = reference && maxOf(maxes, reference.lift);
  if (!reference || !kind || !max) return false;
  const load = max.times(reference.share).times(PRESCRIPTION_STRENGTH.loadShare);
  return (
    standardsValues(kind).some((kg) => !load.greaterThan(kg)) &&
    renfoPlannerBellLoad(max, reference, kind, PRESCRIPTION_STRENGTH) !== null
  );
}

/** `CanTakeStrength` of a skill: strength can be chosen for it, as one of its movements can take it. */
export const renfoPlannerSkillCanTakeStrength = (skill: Skill, movements: MovementCatalogue, maxes: LiftMaxes) =>
  skill.supportedBy.some((s) => renfoPlannerCanTakeStrength(seedOf(movements, s.movement), maxes));

/** The type proposed for a skill from the athlete's progress. */
export function renfoPlannerProposedType(
  skill: Skill,
  progress: SkillProgress,
  movements: MovementCatalogue,
  maxes: LiftMaxes,
): RenfoType {
  if (ROPE_SKILLS.includes(skill.key)) return "base";
  const state = skillProgressStateOf(progress, skill);
  const started = state === "firstRep" || state === "inProgress";
  if (started && renfoPlannerCanTransfer(skill)) return "transfer";
  const heavy = state === "available" || (started && skillFull(skill) <= 5);
  return heavy && renfoPlannerSkillCanTakeStrength(skill, movements, maxes) ? "strength" : "base";
}

/** Whether transfer can be chosen for a skill. */
export const renfoPlannerCanTransfer = (skill: Skill) =>
  !skill.noRenfo && skill.skillset !== NO_TRANSFER_SKILLSET && skill.regressions.length > 0;

/** The type of each skill: the one asked, a text from outside, when it can be chosen; else the proposed one. */
export function renfoPlannerTypes(
  skills: readonly Skill[],
  progress: SkillProgress,
  movements: MovementCatalogue,
  maxes: LiftMaxes,
  asked: Readonly<Record<string, string>> = {},
): RenfoTypes {
  const typeOf = (skill: Skill): RenfoType => {
    const wanted = own(asked, skill.key);
    if (wanted === "base") return "base";
    if (wanted === "strength" && renfoPlannerSkillCanTakeStrength(skill, movements, maxes)) return "strength";
    if (wanted === "transfer" && renfoPlannerCanTransfer(skill)) return "transfer";
    return renfoPlannerProposedType(skill, progress, movements, maxes);
  };
  return Object.fromEntries(skills.map((s) => [s.key, typeOf(s)]));
}

/**
 * What a skill in transfer opens with: the skill itself once a rep of it is done, else its first regression; among
 * those that `can` be done.
 */
export function renfoPlannerPracticeOf(
  skill: Skill,
  progress: SkillProgress,
  movements: MovementCatalogue,
  can: (movement: SeedMovement) => boolean = () => true,
  ofSkill: MovementOfSkill,
): PlannedPractice | null {
  const itself = ownPractice(skill, progress, ofSkill);
  if (itself && can(seedOf(movements, itself.movement))) return itself;
  const regression = skill.regressions.find((r) => can(seedOf(movements, r.movement)));
  return regression ? renfoPlannerPracticeOfRegression(skill, regression, movements) : null;
}

/** `PracticeOf(skill, regression, movements)`: the practice of a regression of a skill. */
export function renfoPlannerPracticeOfRegression(
  skill: Skill,
  regression: SkillRegression,
  movements: MovementCatalogue,
): PlannedPractice {
  const seed = seedOf(movements, regression.movement);
  const kind = DRILLS.includes(seed.name)
    ? "drill"
    : seed.name.startsWith("Negative")
      ? "negative"
      : renfoPlannerIsHeld(seed)
        ? "shortHold"
        : "easier";
  return {
    movement: seed.name,
    practice: { skillKey: skill.key, kind, instruction: regression.instruction },
    prescription: renfoPlannerPracticePrescription(kind, 0),
  };
}

/**
 * `PracticeOf(movement, ...)`: the practice that a movement is among the skills in transfer, the skill itself or one
 * of its regressions; null for any other movement. The C# leaves its name out.
 */
export function renfoPlannerPracticeOfMovement(
  movement: string,
  skills: readonly Skill[],
  types: RenfoTypes,
  progress: SkillProgress,
  movements: MovementCatalogue,
  ofSkill: MovementOfSkill,
): Omit<PlannedPractice, "movement"> | null {
  const key = movementKeyOf(movement);
  for (const skill of skills.filter((s) => own(types, s.key) === "transfer")) {
    const itself = ownPractice(skill, progress, ofSkill);
    const regression = skill.regressions.find((r) => movementKeyOf(r.movement) === key);
    const found =
      itself && movementKeyOf(itself.movement) === key
        ? itself
        : regression && renfoPlannerPracticeOfRegression(skill, regression, movements);
    if (found) return { practice: found.practice, prescription: found.prescription };
  }
  return null;
}

function ownPractice(skill: Skill, progress: SkillProgress, ofSkill: MovementOfSkill): PlannedPractice | null {
  const best = skillProgressLevelOf(progress, skill) ?? 0;
  const movement = best < 1 ? null : ofSkill(skill);
  if (!movement) return null;
  const unit = skill.goal?.unit;
  const kind = ROPE_SKILLS.includes(skill.key) ? "rope" : unit === "seconds" || unit === "metres" ? "hold" : "skill";
  return {
    movement: movement.name,
    practice: { skillKey: skill.key, kind, instruction: null },
    prescription: renfoPlannerPracticePrescription(kind, best),
  };
}

/** The prescription of a practice; `best` is the athlete's best amount of the skill. */
export function renfoPlannerPracticePrescription(kind: PracticeKind, best: number): Prescription {
  const half = Math.max(1, Math.trunc(best / 2));
  const of = (sets: number, reps: number, minReps: number, maxReps: number, restSeconds: number): Prescription => ({
    sets,
    reps,
    minReps,
    maxReps,
    loadShare: Decimal.of(0),
    restSeconds,
    setSeconds: RENFO_PLANNER_SET_SECONDS,
    superset: false,
  });
  switch (kind) {
    case "skill":
    case "hold":
      return of(5, half, half, half, 120);
    case "rope":
      return of(5, half, half, half, 60);
    case "negative":
      return of(5, 1, 1, 3, 120);
    case "shortHold":
      return of(5, 10, 5, 20, 90);
    case "drill":
      return of(5, 5, 5, 10, 60);
    case "easier":
      return of(4, 5, 3, 6, 120);
  }
}

/**
 * The type a movement works for among the chosen skills: that of the first that lists it and is not in base, else
 * base. One that none lists works for strength when the movement it replaces does not work for base. "transfer" is given
 * for a movement of a skill in transfer, though the comment of the C# says strength: they have the same prescription.
 */
export function renfoPlannerTypeOf(
  movement: string,
  skills: readonly Skill[],
  types: RenfoTypes,
  replaced: string | null = null,
): RenfoType {
  const listed = (name: string): RenfoType | null => {
    const key = movementKeyOf(name);
    const found = skills
      .filter((s) => [...s.supportedBy, ...s.fallbacks].some((x) => movementKeyOf(x.movement) === key))
      .map((s) => typeIn(types, s));
    return found.find((type) => type !== "base") ?? found[0] ?? null;
  };
  const type = listed(movement);
  if (type !== null) return type;
  return replaced === null || (listed(replaced) ?? "base") === "base" ? "base" : "strength";
}

/** The barbell load to start with for a lift of this 1RM, rounded as its steps (load-steps.ts). */
export const renfoPlannerLoad = (oneRepMaxKg: Decimal, prescription: Prescription, asSite = false) =>
  loadStepsRoundBarbell(oneRepMaxKg.times(prescription.loadShare), asSite);

/** The barbell load of a movement that is not a lift, from the 1RM of its reference: never under the empty bar. */
export const renfoPlannerBarbellLoad = (
  liftMaxKg: Decimal,
  share: Decimal,
  prescription: Prescription,
  asSite = false,
) => heaviest(EMPTY_BAR_KG, renfoPlannerLoad(liftMaxKg.times(share), prescription, asSite));

/** The closest standard bell, the lighter of two as close; null when the load is too far under the lightest. */
export function renfoPlannerBellLoad(
  liftMaxKg: Decimal,
  reference: BellReference,
  kind: StandardKind,
  prescription: Prescription,
): Decimal | null {
  const target = liftMaxKg.times(reference.share).times(prescription.loadShare);
  const away = (kg: Decimal) => (kg.lessThan(target) ? target.minus(kg) : kg.minus(target));
  const [lightest] = standardsValues(kind).toSorted((a, b) => a.compare(b));
  const [closest] = standardsValues(kind).toSorted((a, b) => away(a).compare(away(b)) || a.compare(b));
  return !lightest || !closest || target.lessThan(lightest.minus(LIGHTEST_MARGIN_KG)) ? null : closest;
}

const OFFERED = { firstRep: 0, inProgress: 0, available: 1, achieved: 2, locked: 3 };

/** The skills of a skillset one can plan for: the started ones, the available ones, then the achieved ones. */
export function renfoPlannerOffered(skillset: Skillset, progress: SkillProgress): readonly Skill[] {
  const place = (skill: Skill) => OFFERED[skillProgressStateOf(progress, skill)];
  return skillset.skills
    .filter((s) => !s.noRenfo && place(s) !== OFFERED.locked)
    .toSorted((a, b) => place(a) - place(b));
}

/** The skills of these keys, in tree order; null when they cannot be planned together. */
export function renfoPlannerChoose(
  keys: readonly string[],
  catalogue: SkillCatalogue,
  progress: SkillProgress,
): readonly Skill[] | null {
  const chosen = catalogue.all.filter((s) => keys.includes(s.key));
  const skillsets = [...groupBy(chosen, (s) => s.skillset).values()];
  const accepted =
    chosen.length > 0 &&
    chosen.length === new Set(keys).size &&
    skillsets.length <= RENFO_PLANNER_MAX_SKILLSETS &&
    skillsets.every((skills) => skills.length <= RENFO_PLANNER_MAX_SKILLS_PER_SKILLSET) &&
    !chosen.some((s) => s.noRenfo || skillProgressStateOf(progress, s) === "locked");
  return accepted ? chosen : null;
}

/**
 * By the name key of a movement, the first skillset in tree order that it works towards among these skills. The practices
 * of a skill in transfer, itself and its regressions, work towards it.
 */
export function renfoPlannerSkillsets(
  skillKeys: readonly string[],
  catalogue: SkillCatalogue,
  movements: MovementCatalogue,
): Readonly<Record<string, string>> {
  const skillsets = new Map<string, string>();
  for (const skill of catalogue.all.filter((s) => skillKeys.includes(s.key))) {
    const itself = movementCatalogueOfSkill(movements, skill);
    const others = [...skill.regressions, ...skill.supportedBy, ...skill.fallbacks].map(({ movement }) => movement);
    for (const name of itself ? [itself.name, ...others] : others) {
      const key = movementKeyOf(name);
      if (!skillsets.has(key)) skillsets.set(key, skill.skillset);
    }
  }
  return Object.fromEntries(skillsets);
}

/**
 * The movements that a draw chooses from to replace one of a Renfo for skills: its variants, then those of the chosen
 * skills, then those of any skill that share a principal muscle. A practice gives way to another regression. In a
 * `superset`, only the movements of the same prescription.
 */
export function renfoPlannerAlternatives(
  current: string,
  chosen: readonly Skill[],
  skills: SkillCatalogue,
  movements: MovementCatalogue,
  inSession: readonly string[],
  drawn: readonly string[],
  superset: boolean,
  types: RenfoTypes,
  maxes: LiftMaxes,
  progress: SkillProgress | null,
  at: AreaFilter | null,
  ofSkill: MovementOfSkill,
): RenfoAlternatives {
  const taken = new Set([...inSession, current].map(movementKeyOf));
  const seen = new Set(drawn.map(movementKeyOf));

  const practised = progress && renfoPlannerPracticeOfMovement(current, chosen, types, progress, movements, ofSkill);
  if (practised) {
    const skill = chosen.find((s) => s.key === practised.practice.skillKey);
    const regressions = [...new Set(skill?.regressions.map((r) => r.movement))].filter(
      (n) => !taken.has(movementKeyOf(n)) && (!at || trainingAreaAllows(at.area, seedOf(movements, n))),
    );
    const unseen = regressions.filter((n) => !seen.has(movementKeyOf(n)));
    return unseen.length > 0
      ? { names: unseen, restarted: false }
      : { names: regressions, restarted: regressions.length > 0 };
  }

  const supports = (s: Skill) => supportsOfSkill(s, movements, types, maxes, at);
  return draw(current, movements, taken, seen, superset, at, {
    prescriptionOf: (m) => renfoPlannerPrescriptionOf(m, renfoPlannerTypeOf(m.name, chosen, types, current), maxes),
    own: chosen.flatMap(supports),
    any: skills.all.flatMap(supports),
    variantsFirst: true,
  });
}

/**
 * The same for a Renfo for lift PRs: the supports of the chosen lifts, then the variants, then the supports of any
 * lift that share a principal muscle; never a chosen lift nor one of its family.
 */
export function renfoPlannerAlternativesForLifts(
  current: string,
  lifts: readonly SeedMovement[],
  movements: MovementCatalogue,
  inSession: readonly string[],
  drawn: readonly string[],
  maxes: LiftMaxes,
  superset = false,
  at: AreaFilter | null = null,
): RenfoAlternatives {
  const taken = new Set([...inSession, current, ...lifts.map((l) => l.name)].map(movementKeyOf));
  const supports = (lift: SeedMovement) => supportsOfLift(lift, lifts, movements, maxes, at);
  return draw(current, movements, taken, new Set(drawn.map(movementKeyOf)), superset, at, {
    prescriptionOf: (m) => renfoPlannerPrescriptionOf(m, "strength", maxes),
    own: lifts.flatMap(supports),
    any: movements.all.filter((m) => m.supportedBy.length > 0).flatMap(supports),
    variantsFirst: false,
  });
}

interface Tiers {
  readonly prescriptionOf: (movement: SeedMovement) => Prescription;
  readonly own: readonly SeedMovement[];
  readonly any: readonly SeedMovement[];
  readonly variantsFirst: boolean;
}

/** The first tier with a movement that is not drawn yet; without one, the first tier that has any starts again. */
function draw(
  current: string,
  movements: MovementCatalogue,
  taken: ReadonlySet<string>,
  seen: ReadonlySet<string>,
  superset: boolean,
  at: AreaFilter | null,
  { prescriptionOf, own: ownSupports, any, variantsFirst }: Tiers,
): RenfoAlternatives {
  const replaced = movementCatalogueFind(movements, movementKeyOf(current));
  const muscles = replaced?.muscles.principal ?? [];
  const gestures = new Set(
    [...taken].map((key) => movementCatalogueFind(movements, key)).flatMap((m) => (m ? [seedMovementGesture(m)] : [])),
  );
  const fits = (m: SeedMovement) =>
    (!superset || !replaced || prescriptionEquals(prescriptionOf(m), prescriptionOf(replaced))) &&
    (!at || areaFilterAllows(at, m, prescriptionOf(m)));
  const free = (from: readonly SeedMovement[]) =>
    [...new Set(from)].filter((m) => !gestures.has(seedMovementGesture(m)) && fits(m));

  const variants = movements.all.filter(
    (m) => m.variantOf !== null && m.variantOf === replaced?.variantOf && !taken.has(movementKeyOf(m.name)) && fits(m),
  );
  const supports = free(ownSupports);
  const similar = free(any.filter((m) => m.muscles.principal.some((muscle) => muscles.includes(muscle))));
  const tiers = (variantsFirst ? [variants, supports, similar] : [supports, variants, similar]).map((tier) =>
    tier.map((m) => m.name),
  );
  for (const tier of tiers) {
    const fresh = tier.filter((n) => !seen.has(movementKeyOf(n)));
    if (fresh.length > 0) return { names: fresh, restarted: false };
  }
  return { names: tiers.find((t) => t.length > 0) ?? [], restarted: true };
}

/**
 * `RenfoPlanner.For`: the Renfo for chosen skills. Each takes its most useful movement that keeps the limits, then the
 * next ones in turn; those that can be spared are dropped, the last first, until the session fits in an hour.
 * `setupSeconds` is the athlete's rest between two parts. The movement of a practice is not proposed a second time
 * (ADR 0073); `practiceAgain` lets it be, as the frozen site does, for the comparison only.
 */
export function renfoPlannerFor(
  skills: readonly Skill[],
  movements: MovementCatalogue,
  warmupSeconds: number,
  setupSeconds: number,
  types: RenfoTypes,
  maxes: LiftMaxes,
  progress: SkillProgress | null,
  at: AreaFilter | null,
  ofSkill: MovementOfSkill,
  practiceAgain = false,
): RenfoProposal {
  const can = (m: SeedMovement) => !at || trainingAreaAllows(at.area, m);
  const inTransfer = (skill: Skill) => progress !== null && typeIn(types, skill) === "transfer";
  const practices = new Map<string, RenfoPart>();
  for (const skill of skills.filter(inTransfer)) {
    const found = progress && renfoPlannerPracticeOf(skill, progress, movements, can, ofSkill);
    if (!found || practices.has(found.movement)) continue;
    const { movement, prescription, practice } = found;
    practices.set(movement, { movements: [movement], prescription, practice });
  }
  const supports = oneVariant(
    skills.map((s) => ({
      supports: supportsOfSkill(s, movements, types, maxes, at).filter((m) => practiceAgain || !practices.has(m.name)),
      strong: typeIn(types, s) !== "base",
    })),
    maxes,
  ).map((names, i) => {
    const skill = skills[i];
    return skill && inTransfer(skill) ? names.slice(0, RENFO_PLANNER_MAX_LOADED_IN_TRANSFER) : names;
  });
  const prescriptionOf = (name: string) =>
    renfoPlannerPrescriptionOf(seedOf(movements, name), renfoPlannerTypeOf(name, skills, types), maxes);
  return fill(supports, prescriptionOf, movements, [...practices.values()], [], warmupSeconds, setupSeconds);
}

/**
 * The Renfo for one or two lift PRs: the Force part of each, then their supports, each worked for strength. The lifts
 * are loaded from `liftMaxes`, which must have them all, and their supports from `maxes`.
 */
export function renfoPlannerForLifts(
  lifts: readonly SeedMovement[],
  movements: MovementCatalogue,
  maxes: LiftMaxes,
  liftMaxes: LiftMaxes,
  barKg: Decimal,
  warmupSeconds = RENFO_PLANNER_WARMUP_SECONDS,
  setupSeconds = RENFO_PLANNER_SETUP_SECONDS,
  at: AreaFilter | null = null,
): RenfoProposal {
  const parts = lifts.map((lift) => {
    const max = maxOf(liftMaxes, lift.name);
    if (!max) throw new RangeError(`"${lift.name}" has no 1RM to load it from`);
    return renfoPlannerLiftPartOf(lift, max, barKg);
  });
  const supports = oneVariant(
    lifts.map((l) => ({ supports: supportsOfLift(l, lifts, movements, maxes, at), strong: true })),
    maxes,
  );
  const prescriptionOf = (name: string) => renfoPlannerPrescriptionOf(seedOf(movements, name), "strength", maxes);
  return fill(supports, prescriptionOf, movements, [], parts, warmupSeconds, setupSeconds);
}

/** The movements that build towards a skill and can be done here; its fallbacks only when none of them can. */
function supportsOfSkill(
  skill: Skill,
  movements: MovementCatalogue,
  types: RenfoTypes,
  maxes: LiftMaxes,
  at: AreaFilter | null,
): readonly SeedMovement[] {
  const kept = supportsHere(skill.supportedBy, typeIn(types, skill), movements, maxes, at);
  return !at || kept.length > 0 ? kept : supportsHere(skill.fallbacks, typeIn(types, skill), movements, maxes, at);
}

/** Those of a chosen lift, without the family of any chosen lift. */
function supportsOfLift(
  lift: SeedMovement,
  lifts: readonly SeedMovement[],
  movements: MovementCatalogue,
  maxes: LiftMaxes,
  at: AreaFilter | null,
): readonly SeedMovement[] {
  const families = lifts.map(seedMovementGesture);
  return supportsHere(lift.supportedBy, "strength", movements, maxes, at).filter(
    (m) => !families.includes(seedMovementGesture(m)),
  );
}

const supportsHere = (
  supports: readonly SkillSupport[],
  type: RenfoType,
  movements: MovementCatalogue,
  maxes: LiftMaxes,
  at: AreaFilter | null,
): readonly SeedMovement[] =>
  supports
    .map((x) => seedOf(movements, x.movement))
    .filter((m) => !at || areaFilterAllows(at, m, renfoPlannerPrescriptionOf(m, type, maxes)));

/**
 * The names of each list with one movement a family of variants, at the place of the first. The lists in strength choose
 * first, a movement that can take strength when there is one; the others count the variant that is kept as theirs.
 */
function oneVariant(
  lists: readonly { readonly supports: readonly SeedMovement[]; readonly strong: boolean }[],
  maxes: LiftMaxes,
): readonly (readonly string[])[] {
  const kept = new Map<string, string>();
  for (const { supports, strong } of lists.toSorted((a, b) => Number(b.strong) - Number(a.strong))) {
    for (const [family, variants] of groupBy(supports, seedMovementGesture)) {
      const heavy = strong ? variants.find((m) => renfoPlannerCanTakeStrength(m, maxes)) : undefined;
      if (!kept.has(family)) kept.set(family, (heavy ?? variants[0]).name);
    }
  }
  return lists.map(({ supports }) =>
    [...new Set(supports.map(seedMovementGesture))].flatMap((family) => kept.get(family) ?? []),
  );
}

/** The movements chosen from the lists, after what opens the session, which counts in every limit. */
function fill(
  supports: readonly (readonly string[])[],
  prescriptionOf: (name: string) => Prescription,
  movements: MovementCatalogue,
  practices: readonly RenfoPart[],
  lifts: readonly LiftPart[],
  warmupSeconds: number,
  setupSeconds: number,
): RenfoProposal {
  const opening = practices.length + lifts.length;
  const room = Math.max(1, RENFO_PLANNER_MAX_MOVEMENTS - opening);
  const blocksLeft = Math.max(1, RENFO_PLANNER_MAX_BLOCKS - opening);
  const liftSeconds = sum(lifts, (l) => setupSeconds + secondsOfLift(l));
  const arranged = (names: readonly string[]) => arrange(names, movements, prescriptionOf, blocksLeft);
  let chosen: readonly string[] = [];

  const keepsAfter = (from: readonly string[], candidate: string) => {
    const now = arranged(from);
    const then = arranged([...from, candidate]);
    return then.extra === 0 && then.forced <= now.forced && then.excess <= now.excess;
  };

  supports.forEach((names, i) => {
    const [mostUseful] = names;
    if (mostUseful === undefined || names.some((n) => chosen.includes(n))) return;
    // Each list after this one still has a movement that keeps the limits.
    const leavesRoom = (candidate: string) => {
      const then = [...chosen, candidate];
      return supports
        .slice(i + 1)
        .every(
          (next) => next.length === 0 || next.some((n) => then.includes(n)) || next.some((n) => keepsAfter(then, n)),
        );
    };
    const keeping = names.filter((n) => keepsAfter(chosen, n));
    chosen = [...chosen, keeping.find(leavesRoom) ?? keeping[0] ?? mostUseful];
  });

  for (let added = true; added && chosen.length < room; ) {
    added = false;
    for (const names of supports) {
      if (chosen.length >= room) break;
      const next = names.find((n) => !chosen.includes(n) && keepsAfter(chosen, n));
      if (next === undefined) continue;
      chosen = [...chosen, next];
      added = true;
    }
  }

  while (true) {
    const kept = chosen;
    const blocks = [...practices, ...arranged(kept).blocks];
    const seconds =
      liftSeconds +
      sum(blocks, ({ movements: names, prescription: p }) => {
        return setupSeconds + p.sets * (names.length * p.setSeconds + p.restSeconds);
      });
    const spare = kept.findLast((name) =>
      supports.every((names) => !names.includes(name) || names.filter((n) => kept.includes(n)).length > 1),
    );
    if (seconds + warmupSeconds <= RENFO_PLANNER_MAX_SECONDS || spare === undefined) return { blocks, seconds, lifts };
    chosen = kept.filter((name) => name !== spare);
  }
}

/** The Force part of a lift; its loads are to the nearest 2.5 kg, never under the athlete's bar. */
export function renfoPlannerLiftPartOf(lift: SeedMovement, oneRepMaxKg: Decimal, barKg: Decimal): LiftPart {
  const prescription = lift.drop ? PRESCRIPTION_DROP_LIFT : PRESCRIPTION_LIFT;
  const load = (share: Decimal) => heaviest(barKg, nearest(oneRepMaxKg.times(share), LIFT_STEP_KG));
  const working: LiftSet = { reps: prescription.reps, loadKg: load(prescription.loadShare), isWarmup: false };
  return {
    lift: lift.name,
    oneRepMaxKg,
    prescription,
    sets: [
      ...LIFT_WARMUP.map(({ reps, share }) => ({ reps, loadKg: load(share), isWarmup: true })),
      ...Array.from({ length: prescription.sets }, () => working),
    ],
  };
}

/** Each set and its rest, without the setup before the part. */
const secondsOfLift = ({ sets, prescription }: LiftPart) =>
  sum(
    sets,
    (s) => prescription.setSeconds + (s.isWarmup ? RENFO_PLANNER_LIFT_WARMUP_REST_SECONDS : prescription.restSeconds),
  );

/** The lifts of these names, in the order given: one or two that have supports, else null. */
export function renfoPlannerChooseLifts(
  names: readonly string[],
  movements: MovementCatalogue,
): readonly SeedMovement[] | null {
  const keys = names.map(movementKeyOf);
  const lifts = keys.flatMap((key) => movementCatalogueFind(movements, key) ?? []);
  const accepted =
    lifts.length >= 1 &&
    lifts.length <= RENFO_PLANNER_MAX_LIFTS &&
    lifts.length === keys.length &&
    new Set(keys).size === keys.length &&
    lifts.every((l) => l.isLift && l.supportedBy.length > 0);
  return accepted ? lifts : null;
}

/** The sets of each targeted warm-up movement: they fill 6 minutes, about a minute each. */
export const renfoPlannerWarmupSets = (targeted: number) =>
  targeted === 0 ? 0 : Math.max(1, Decimal.of(6).dividedBy(targeted).round(0, "awayFromZero").toInteger());

/** Movements as parts, and what they break. */
interface Arrangement {
  readonly blocks: readonly RenfoPart[];
  /** Parts beyond the most allowed. */
  readonly extra: number;
  /** Supersets whose movements share a principal muscle. */
  readonly forced: number;
  /** Parts beyond the most allowed for a muscle. */
  readonly excess: number;
}

/**
 * The best arrangement: no more parts than allowed, then as few shared principal muscles as can be, as few muscles in
 * too many parts, as many supersets, and as few other muscles shared. The strength parts come first, then the power
 * ones, then the base ones; in each, the supersets first.
 */
function arrange(
  names: readonly string[],
  movements: MovementCatalogue,
  prescriptionOf: (name: string) => Prescription,
  maxBlocks: number,
): Arrangement {
  const entries: readonly Entry[] = names.map((name) => {
    const { principal, secondary } = seedOf(movements, name).muscles;
    return { name, prescription: prescriptionOf(name), principal, muscles: [...principal, ...secondary] };
  });
  const [first, ...others] = splits(entries).map((blocks) => ({ blocks, score: scoreOf(blocks, maxBlocks) }));
  if (!first) throw new RangeError("No arrangement");
  // The first of those with the lowest score.
  const best = others.reduce((a, b) => (compareScores(b.score, a.score) < 0 ? b : a), first);
  const [extra, forced, excess] = best.score;
  const rank = ({ prescription: p }: RenfoPart) =>
    prescriptionEquals(p, PRESCRIPTION_STRENGTH) ? 0 : prescriptionEquals(p, PRESCRIPTION_POWER) ? 1 : 2;
  const blocks = best.blocks
    .map(
      (block): RenfoPart => ({
        movements: block.map((e) => e.name),
        prescription: block[0].prescription,
        practice: null,
      }),
    )
    .toSorted((a, b) => rank(a) - rank(b) || b.movements.length - a.movements.length);
  return { blocks, extra, forced, excess };
}

interface Entry {
  readonly name: string;
  readonly prescription: Prescription;
  readonly principal: readonly string[];
  /** The principal and the secondary ones. */
  readonly muscles: readonly string[];
}

type Block = readonly [Entry] | readonly [Entry, Entry];

/** Every way to do these movements alone or by two. */
function splits(left: readonly Entry[]): readonly (readonly Block[])[] {
  const [first, ...others] = left;
  if (!first) return [[]];
  const paired = others
    .filter((e) => first.prescription.superset && prescriptionEquals(e.prescription, first.prescription))
    .flatMap((other) =>
      splits(others.filter((e) => e !== other)).map((rest): readonly Block[] => [[first, other], ...rest]),
    );
  return [...paired, ...splits(others).map((rest): readonly Block[] => [[first], ...rest])];
}

type Score = readonly [extra: number, forced: number, excess: number, supersets: number, overlap: number];

function scoreOf(blocks: readonly Block[], maxBlocks: number): Score {
  let forced = 0;
  let overlap = 0;
  let supersets = 0;
  const parts = new Map<string, number>();
  for (const [a, b] of blocks) {
    for (const muscle of new Set([...a.principal, ...(b?.principal ?? [])])) {
      parts.set(muscle, (parts.get(muscle) ?? 0) + 1);
    }
    if (!b) continue;
    supersets++;
    if (a.principal.some((muscle) => b.principal.includes(muscle))) forced++;
    overlap += new Set(a.muscles.filter((muscle) => b.muscles.includes(muscle))).size;
  }
  const excess = sum([...parts.values()], (count) => Math.max(0, count - RENFO_PLANNER_MAX_BLOCKS_PER_MUSCLE));
  return [Math.max(0, blocks.length - maxBlocks), forced, excess, -supersets, overlap];
}

const compareScores = (a: Score, b: Score) => a[0] - b[0] || a[1] - b[1] || a[2] - b[2] || a[3] - b[3] || a[4] - b[4];

const seedOf = (movements: MovementCatalogue, name: string): SeedMovement => {
  const seed = movementCatalogueFind(movements, movementKeyOf(name));
  if (!seed) throw new RangeError(`"${name}" is not in the seed`);
  return seed;
};

const own = <T>(dictionary: Readonly<Record<string, T>>, key: string): T | null =>
  Object.hasOwn(dictionary, key) ? (dictionary[key] ?? null) : null;

const typeIn = (types: RenfoTypes, skill: Skill): RenfoType => own(types, skill.key) ?? "base";

const maxOf = (maxes: LiftMaxes, lift: string) => own(maxes, movementKeyOf(lift));

const heaviest = (a: Decimal, b: Decimal) => (b.greaterThan(a) ? b : a);

const nearest = (kg: Decimal, step: Decimal) => kg.dividedBy(step).round(0, "awayFromZero").times(step);

const sum = <T>(items: readonly T[], of: (item: T) => number) => items.reduce((total, item) => total + of(item), 0);

/** The items by key, the keys and the items in the order given, as `ToLookup`. */
function groupBy<T>(items: readonly T[], keyOf: (item: T) => string): ReadonlyMap<string, [T, ...T[]]> {
  const groups = new Map<string, [T, ...T[]]>();
  for (const item of items) {
    const group = groups.get(keyOf(item));
    if (group) group.push(item);
    else groups.set(keyOf(item), [item]);
  }
  return groups;
}
