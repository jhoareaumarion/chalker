import { movementKeyOf } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import { movementCatalogueOfSkill, type SkillSupportEntry, supportReader } from "./movement-catalogue-rules";
import {
  flag,
  InvalidCatalogueError,
  list,
  oneOf,
  optional,
  readSeedFile,
  record,
  text,
  whole,
  withDefault,
} from "./seed-file";
import { SKILL_ACHIEVEMENT_KEY_MAX_LENGTH } from "./skill-achievement";
import {
  newSkillCatalogue,
  type Skill,
  type SkillCatalogue,
  type SkillGoal,
  type SkillGoalUnit,
  type SkillRegression,
  type SkillSupport,
  type Skillset,
  type SupportEvidence,
  skillCatalogueLeadsTo,
} from "./skill-catalogue";
import { skillTreeLayoutProblems } from "./skill-tree-layout";
import { trim } from "./strings";

// SkillCatalogue.cs, the rest: the check of the seed and the searches.

/** The skill with this key, if any. */
export const skillCatalogueFind = (catalogue: SkillCatalogue, key: string): Skill | null =>
  catalogue.byKey.get(key) ?? null;

/** My level: the achieved skills that no other achieved skill follows, in display order. */
export const skillCatalogueLevel = (catalogue: SkillCatalogue, achieved: ReadonlySet<string>): readonly Skill[] =>
  catalogue.all.filter(
    (s) => achieved.has(s.key) && !skillCatalogueLeadsTo(catalogue, s.key).some((next) => achieved.has(next.key)),
  );

type RegressionEntry = Omit<SkillRegression, "movement"> & { movement: string | null };

interface SeedSkill {
  key: string | null;
  name: string | null;
  requires: string[] | null;
  place: { column: number; row: number | null } | null;
  goal: SkillGoal | null;
  supportedBy: SkillSupportEntry[] | null;
  levels: number[] | null;
  noRenfo: boolean | null;
  regressions: RegressionEntry[] | null;
}

interface SeedSkillset {
  key: string | null;
  skills: SeedSkill[] | null;
}

const fileReader = record<{ skillsets: SeedSkillset[] | null }>({
  skillsets: optional(
    list(
      record<SeedSkillset>({
        key: optional(text),
        skills: optional(
          list(
            record<SeedSkill>({
              key: optional(text),
              name: optional(text),
              requires: optional(list(text)),
              place: optional(record({ column: withDefault(whole, 0), row: optional(whole) })),
              goal: optional(
                record<SkillGoal>({
                  amount: withDefault(whole, 0),
                  unit: withDefault(
                    oneOf<SkillGoalUnit>(["reps", "repsPerLeg", "seconds", "metres", "climbs"]),
                    "reps",
                  ),
                }),
              ),
              supportedBy: optional(list(supportReader)),
              levels: optional(list(whole)),
              noRenfo: optional(flag),
              regressions: optional(
                list(
                  record<RegressionEntry>({
                    movement: optional(text),
                    evidence: withDefault(
                      oneOf<SupportEvidence>(["training", "weakTraining", "emg", "coaching", "inference"]),
                      "training",
                    ),
                    instruction: optional(text),
                  }),
                ),
              ),
            }),
          ),
        ),
      }),
    ),
  ),
});

// `$` of C# also takes a line break at the end.
const SLUG = /^[a-z0-9]+(-[a-z0-9]+)*\n?$/;

const isKey = (key: string) => key.length <= SKILL_ACHIEVEMENT_KEY_MAX_LENGTH && SLUG.test(key);

const invalid = (errors: readonly string[]) => new InvalidCatalogueError("skill", errors);

/**
 * Reads and validates the seed file. Throws `InvalidCatalogueError` listing every problem. With `movements`, every
 * supporting movement must be one of them.
 */
export function skillCatalogueParse(json: string, movements: MovementCatalogue | null = null): SkillCatalogue {
  const file = readSeedFile("skill", json, fileReader);
  const errors: string[] = [];
  const skillsets: Skillset[] = [];
  const skillsetKeys = new Set<string>();
  const skills = new Map<string, Skill>();
  for (const skillset of file?.skillsets ?? []) {
    const skillsetKey = skillset.key ?? "";
    if (!isKey(skillsetKey) || skillsetKeys.has(skillsetKey)) {
      errors.push(`Skillset '${skillsetKey}': the key is a unique lower-case slug.`);
    }
    if (isKey(skillsetKey)) skillsetKeys.add(skillsetKey);

    const members: Skill[] = [];
    for (const entry of skillset.skills ?? []) {
      const supports = (entry.supportedBy ?? []) as SkillSupport[];
      let skill: Skill = {
        key: entry.key ?? "",
        name: entry.name ?? "",
        skillset: skillsetKey,
        requires: entry.requires ?? [],
        column: entry.place?.column ?? 0,
        row: entry.place?.row ?? null,
        goal: entry.goal,
        supportedBy: supports.filter((s) => !s.fallback),
        fallbacks: supports.filter((s) => s.fallback),
        // A regression without a movement is refused below: nothing is built from it.
        regressions: (entry.regressions ?? []) as SkillRegression[],
        levels: [entry.goal?.amount ?? 1],
        noRenfo: entry.noRenfo ?? false,
      };
      const { levels } = entry;
      if (levels !== null) {
        if (
          levels.length === 0 ||
          (levels[0] ?? 0) < 1 ||
          levels.some((level, i) => i > 0 && level <= (levels[i - 1] ?? 0))
        ) {
          errors.push(`'${skill.key}': the levels are at least 1 and strictly increasing.`);
        } else if (levels.at(-1) !== skill.goal?.amount) {
          errors.push(`'${skill.key}': the last level is the amount of the goal.`);
        } else {
          skill = { ...skill, levels };
        }
      }

      if (!isKey(skill.key)) {
        errors.push(
          `'${skill.key}': a key is a lower-case slug of at most ${SKILL_ACHIEVEMENT_KEY_MAX_LENGTH} characters.`,
        );
      } else if (skills.has(skill.key)) {
        errors.push(`'${skill.key}': the key is listed twice.`);
      } else {
        skills.set(skill.key, skill);
      }
      if (trim(skill.name) === "") errors.push(`'${skill.key}': a name is required.`);
      if (skill.goal !== null && skill.goal.amount < 1) {
        errors.push(`'${skill.key}': the amount of the goal is at least 1.`);
      }
      errors.push(...supportProblems(skill, movements), ...regressionProblems(skill, movements));
      members.push(skill);
    }
    skillsets.push({ key: skillsetKey, skills: members });
  }

  for (const skill of skills.values()) {
    errors.push(
      ...skill.requires.filter((r) => !skills.has(r)).map((r) => `'${skill.key}': unknown prerequisite '${r}'.`),
    );
  }
  errors.push(...cycles(skills));
  if (skills.size === 0 && errors.length === 0) errors.push("The file lists no skill.");
  if (errors.length > 0) throw invalid(errors);

  const catalogue = newSkillCatalogue(skillsets);
  const layout = skillTreeLayoutProblems(catalogue);
  if (layout.length > 0) throw invalid(layout);
  return catalogue;
}

const unknownMovement = (movements: MovementCatalogue | null, key: string) => {
  if (movements === null) return false;
  const found = movementCatalogueFind(movements, key);
  return found === null || found.isRest;
};

function supportProblems(skill: Skill, movements: MovementCatalogue | null): string[] {
  const problems: string[] = [];
  const seen = new Set<string>();
  for (const support of [...skill.supportedBy, ...skill.fallbacks] as readonly SkillSupportEntry[]) {
    const key = movementKeyOf(support.movement ?? "");
    const name = support.movement ?? "";
    if (seen.has(key)) problems.push(`'${skill.key}': '${name}' is listed twice.`);
    else if (unknownMovement(movements, key)) problems.push(`'${skill.key}': unknown movement '${name}'.`);
    seen.add(key);
  }
  return problems;
}

/**
 * A skill that can have a Renfo has regressions, each a movement of the catalogue listed once, with an instruction
 * that is a slug; and a movement of its own name, so that a part can hold the skill.
 */
function regressionProblems(skill: Skill, movements: MovementCatalogue | null): string[] {
  // The fixtures of tests give no catalogue of movements, and none of regressions.
  if (movements === null) return [];
  if (skill.noRenfo) {
    return skill.regressions.length > 0 ? [`'${skill.key}': a skill without a Renfo has no regressions.`] : [];
  }

  const problems: string[] = [];
  if (skill.regressions.length === 0) {
    problems.push(`'${skill.key}': a skill that can have a Renfo lists its regressions.`);
  }
  const seen = new Set<string>();
  for (const regression of skill.regressions as readonly RegressionEntry[]) {
    const key = movementKeyOf(regression.movement ?? "");
    const name = regression.movement ?? "";
    const pair = JSON.stringify([key, regression.instruction]);
    if (seen.has(pair)) problems.push(`'${skill.key}': the regression '${name}' is listed twice.`);
    else if (unknownMovement(movements, key)) problems.push(`'${skill.key}': unknown regression '${name}'.`);
    seen.add(pair);
    if (regression.instruction !== null && !isKey(regression.instruction)) {
      problems.push(`'${skill.key}': the instruction of '${name}' is a lower-case slug.`);
    }
  }
  if (movementCatalogueOfSkill(movements, skill) === null) {
    problems.push(`'${skill.key}': no movement is named like the skill.`);
  }
  return problems;
}

function cycles(skills: ReadonlyMap<string, Skill>): string[] {
  const done = new Set<string>();
  const path = new Set<string>();
  const found: string[] = [];
  function visit(key: string) {
    const skill = skills.get(key);
    if (done.has(key) || !skill) return;
    if (path.has(key)) {
      found.push(`'${key}': the prerequisites form a cycle.`);
      return;
    }
    path.add(key);
    for (const required of skill.requires) visit(required);
    path.delete(key);
    done.add(key);
  }
  for (const key of skills.keys()) visit(key);
  return found;
}
