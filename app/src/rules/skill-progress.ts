import { Decimal } from "./decimal";
import { type Skill, type SkillCatalogue, type SkillState, type Skillset, skillFull } from "./skill-catalogue";

// SkillProgress.cs: one athlete on the tree.

/** `newSkillProgress` makes one. */
export interface SkillProgress {
  /** The level reached, by the key of a skill; none is above the goal. */
  readonly levels: ReadonlyMap<string, number>;
  /** The skills fully unlocked. */
  readonly achieved: ReadonlySet<string>;
  /** The skills with a level below the goal. */
  readonly started: ReadonlySet<string>;
}

/** From the level stored for each skill. A skill no longer in the tree is ignored. */
export function newSkillProgress(catalogue: SkillCatalogue, stored: Readonly<Record<string, number>>): SkillProgress {
  const levels = new Map<string, number>();
  const achieved = new Set<string>();
  const started = new Set<string>();
  for (const skill of catalogue.all) {
    const level = Object.hasOwn(stored, skill.key) ? stored[skill.key] : undefined;
    if (level === undefined) continue;
    const full = skillFull(skill);
    levels.set(skill.key, Math.min(level, full));
    (level >= full ? achieved : started).add(skill.key);
  }
  return { levels, achieved, started };
}

/** The level reached, or null. */
export const skillProgressLevelOf = (progress: SkillProgress, skill: Skill) => progress.levels.get(skill.key) ?? null;

export function skillProgressStateOf(progress: SkillProgress, skill: Skill): SkillState {
  const level = skillProgressLevelOf(progress, skill);
  if (level !== null) return skillProgressStateAt(skill, level);
  return skill.requires.every((key) => progress.achieved.has(key)) ? "available" : "locked";
}

/**
 * The next skill to work on: in the first skillset that has one, the started skill closest to its goal, else the first
 * available. Null when every skill is achieved.
 */
export function skillProgressNext(progress: SkillProgress, skillsets: readonly Skillset[]): Skill | null {
  const done = (skill: Skill) => Decimal.of(progress.levels.get(skill.key) ?? 0).dividedBy(skillFull(skill));
  for (const { skills } of skillsets) {
    const [closest] = skills.filter((s) => progress.started.has(s.key)).toSorted((a, b) => done(b).compare(done(a)));
    const next = closest ?? skills.find((s) => skillProgressStateOf(progress, s) === "available");
    if (next) return next;
  }
  return null;
}

/** The state of a skill at one of its levels. */
export function skillProgressStateAt(skill: Skill, level: number): SkillState {
  if (level >= skillFull(skill)) return "achieved";
  return level <= (skill.levels[0] ?? 0) ? "firstRep" : "inProgress";
}
