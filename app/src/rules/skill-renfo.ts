import type { PlaceCatalogue } from "./place-catalogue";
import { placeCatalogueFindArea } from "./place-catalogue-rules";
import { RENFO_PLANNER_MAX_SKILLSETS, renfoPlannerChoose, renfoPlannerOffered } from "./renfo-planner-rules";
import type { Skill, SkillCatalogue, Skillset } from "./skill-catalogue";
import type { SkillProgress } from "./skill-progress";

// Pages/Skills/Renfo.cshtml.cs: the choices of a Renfo for skills: 1 or 2 skillsets, then 1 or 2 skills in each, and the
// place.

/** The area chosen at first: the main floor, where nothing is left out. */
export const SKILL_RENFO_DEFAULT_AREA = "mvp-floor";

export interface SkillsetChoice {
  readonly skillset: Skillset;
  readonly achieved: number;
  readonly started: number;
}

/** The skillsets that have a skill to offer. */
export const skillRenfoSkillsets = (tree: SkillCatalogue, progress: SkillProgress): readonly SkillsetChoice[] =>
  tree.skillsets
    .filter((f) => renfoPlannerOffered(f, progress).length > 0)
    .map((skillset) => ({
      skillset,
      achieved: skillset.skills.filter((s) => progress.achieved.has(s.key)).length,
      started: skillset.skills.filter((s) => progress.started.has(s.key)).length,
    }));

/** The skillsets of these keys with the skills they offer; null when there are none, or too many. A key not offered is ignored. */
export function skillRenfoSkills(
  tree: SkillCatalogue,
  progress: SkillProgress,
  skillsets: readonly string[],
): readonly { readonly skillset: Skillset; readonly skills: readonly Skill[] }[] | null {
  const chosen = skillRenfoSkillsets(tree, progress).filter((f) => skillsets.includes(f.skillset.key));
  if (chosen.length === 0 || chosen.length > RENFO_PLANNER_MAX_SKILLSETS) return null;
  return chosen.map(({ skillset }) => ({ skillset, skills: renfoPlannerOffered(skillset, progress) }));
}

/** The skills to plan for, in tree order; null for a choice that breaks a rule: each skillset chosen needs a skill. */
export function skillRenfoChoose(
  tree: SkillCatalogue,
  progress: SkillProgress,
  places: PlaceCatalogue,
  choice: { readonly skillsets: readonly string[]; readonly skills: readonly string[]; readonly area: string },
): readonly Skill[] | null {
  const offered = skillRenfoSkills(tree, progress, choice.skillsets);
  const chosen = renfoPlannerChoose(choice.skills, tree, progress);
  if (!offered || !chosen || placeCatalogueFindArea(places, choice.area) === null) return null;
  const keys = offered.map((f) => f.skillset.key);
  const covered = keys.every((key) => chosen.some((s) => s.skillset === key));
  return covered && chosen.every((s) => keys.includes(s.skillset)) ? chosen : null;
}
