import type { Decimal } from "./decimal";
import { movementKeyOf } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import {
  RENFO_PLANNER_BARBELL_REFERENCES,
  RENFO_PLANNER_BELL_REFERENCES,
  type RenfoType,
  renfoPlannerIsHeld,
} from "./renfo-planner-rules";
import { type Skill, type SkillState, skillFull } from "./skill-catalogue";

// PlanTypes.cshtml.cs: the rule of the page that chooses the type of each skill.

/** Why a type is proposed for a skill: the end of the name of its text, Plan.Types.Why.* on the site. */
export type PlanTypeReason =
  | { readonly why: "noMax"; readonly lift: string }
  | { readonly why: "longGoal"; readonly goal: number }
  | { readonly why: "transfer" | "nothingHeavy" | "notDone" | "shortGoal" | "achieved" | "endurance" };

/** `strong` tells whether strength can be chosen; when it cannot, the reason says what it needs. */
export function planTypesWhy(
  skill: Skill,
  state: SkillState,
  proposed: RenfoType,
  strong: boolean,
  maxes: Readonly<Record<string, Decimal>>,
  movements: MovementCatalogue,
): PlanTypeReason {
  if (proposed === "transfer") return { why: "transfer" };
  if (!strong) {
    // The lifts whose 1RM would let a movement of the skill be loaded heavy.
    const lift = skill.supportedBy
      .map((s) => movementCatalogueFind(movements, movementKeyOf(s.movement)))
      .flatMap((m) => (m && !m.power && !m.isolation && !renfoPlannerIsHeld(m) ? [m] : []))
      .map((m) => (m.isLift ? m.name : referenceOf(m.name)))
      .find((name) => name !== null && !Object.hasOwn(maxes, movementKeyOf(name)));
    return lift ? { why: "noMax", lift } : { why: "nothingHeavy" };
  }
  if (proposed === "strength") return { why: state === "available" ? "notDone" : "shortGoal" };
  if (state === "achieved") return { why: "achieved" };
  const goal = skillFull(skill);
  return (state === "firstRep" || state === "inProgress") && goal > 5
    ? { why: "longGoal", goal }
    : { why: "endurance" };
}

function referenceOf(name: string): string | null {
  if (Object.hasOwn(RENFO_PLANNER_BARBELL_REFERENCES, name))
    return RENFO_PLANNER_BARBELL_REFERENCES[name]?.lift ?? null;
  return Object.hasOwn(RENFO_PLANNER_BELL_REFERENCES, name)
    ? (RENFO_PLANNER_BELL_REFERENCES[name]?.lift ?? null)
    : null;
}
