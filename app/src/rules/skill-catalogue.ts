// SkillCatalogue.cs: the data. Reading and checking the seed, and the other searches, come with #1074.

/** A skill of the seed. `requires` holds the keys of the skills that come before it. */
export interface Skill {
  readonly key: string;
  readonly name: string;
  /** The key of its skillset. */
  readonly skillset: string;
  readonly requires: readonly string[];
  /** Its column in the drawing of its skillset, from 0. */
  readonly column: number;
  /** A row lower than its rank; null for the rank. */
  readonly row: number | null;
  readonly goal: SkillGoal | null;
  /** The movements that build towards it, the most useful first. */
  readonly supportedBy: readonly SkillSupport[];
  /** Those that stand in for them where none can be done. */
  readonly fallbacks: readonly SkillSupport[];
  /** The movements that are easier than the skill, the most useful first. */
  readonly regressions: readonly SkillRegression[];
  /** The amounts an athlete can record, from the first rep up to the goal: one at least. */
  readonly levels: readonly number[];
  /** No Renfo is planned for it. */
  readonly noRenfo: boolean;
}

/** A movement, by its name in the catalogue, that builds towards a skill or a lift. */
export interface SkillSupport {
  readonly movement: string;
  readonly level: SupportLevel;
  readonly evidence: SupportEvidence;
  readonly fallback: boolean;
}

export interface SkillRegression {
  readonly movement: string;
  readonly evidence: SupportEvidence;
  /** The key of an instruction, for a movement done differently. */
  readonly instruction: string | null;
}

export type SupportLevel = "principal" | "secondary" | "support";

export type SupportEvidence = "training" | "weakTraining" | "emg" | "coaching" | "inference";

export type SkillGoalUnit = "reps" | "repsPerLeg" | "seconds" | "metres" | "climbs";

/** An unbroken set to reach. */
export interface SkillGoal {
  readonly amount: number;
  readonly unit: SkillGoalUnit;
}

export interface Skillset {
  readonly key: string;
  readonly skills: readonly Skill[];
}

/** Where an athlete stands on a skill. Only "achieved" unlocks what follows. */
export type SkillState = "locked" | "available" | "firstRep" | "inProgress" | "achieved";

/** The skill tree: `newSkillCatalogue` makes one. */
export interface SkillCatalogue {
  /** In display order, as the skills of each. */
  readonly skillsets: readonly Skillset[];
  readonly all: readonly Skill[];
  readonly byKey: ReadonlyMap<string, Skill>;
}

export function newSkillCatalogue(skillsets: readonly Skillset[]): SkillCatalogue {
  const all = skillsets.flatMap((f) => f.skills);
  return { skillsets, all, byKey: new Map(all.map((s) => [s.key, s])) };
}

/** The skill with this key, which must be in the tree. */
export function skillCatalogueGet(catalogue: SkillCatalogue, key: string): Skill {
  const skill = catalogue.byKey.get(key);
  if (!skill) throw new RangeError(`"${key}" is not a skill`);
  return skill;
}

/** The skills this one comes before, in display order. */
export const skillCatalogueLeadsTo = (catalogue: SkillCatalogue, key: string): readonly Skill[] =>
  catalogue.all.filter((s) => s.requires.includes(key));

/** The level of a full unlock: the goal. */
export function skillFull(skill: Skill): number {
  const full = skill.levels.at(-1);
  if (full === undefined) throw new RangeError(`"${skill.key}" has no level`);
  return full;
}
