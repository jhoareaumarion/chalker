import { type Skill, type SkillCatalogue, skillCatalogueGet, skillCatalogueLeadsTo } from "./skill-catalogue";
import type { SkillProgress } from "./skill-progress";

// SkillDeclaration.cs: one tap marks a skill with every prerequisite it is missing, or removes it with every achieved
// skill that depends on it (ADR 0044).

/**
 * What a tap on a skill that is not achieved marks: the skill, then every skill it requires, directly or not, in any
 * skillset, that is not achieved yet (a started one included). Empty when the skill is already achieved.
 */
export function skillDeclarationToMark(catalogue: SkillCatalogue, progress: SkillProgress, key: string): Skill[] {
  if (progress.achieved.has(key)) return [];

  const marked: Skill[] = [];
  const seen = new Set<string>();
  const waiting = [key];
  // The loop also goes through what it adds to the list.
  for (const next of waiting) {
    if (seen.has(next)) continue;
    seen.add(next);

    // An achieved prerequisite stays as it is, but what it requires is still looked at.
    const skill = skillCatalogueGet(catalogue, next);
    if (!progress.achieved.has(next)) marked.push(skill);
    waiting.push(...skill.requires);
  }
  return marked;
}

/**
 * What a tap on an achieved skill removes: the skill, then every achieved skill that requires it, directly or not. A
 * started skill that depends on it keeps its level. Empty when the skill is not achieved.
 */
export function skillDeclarationToRemove(catalogue: SkillCatalogue, progress: SkillProgress, key: string): Skill[] {
  if (!progress.achieved.has(key)) return [];

  const removed: Skill[] = [];
  const seen = new Set<string>();
  const waiting = [key];
  for (const next of waiting) {
    if (seen.has(next)) continue;
    seen.add(next);
    if (!progress.achieved.has(next)) continue;

    removed.push(skillCatalogueGet(catalogue, next));
    waiting.push(...skillCatalogueLeadsTo(catalogue, next).map((dependant) => dependant.key));
  }
  return removed;
}
