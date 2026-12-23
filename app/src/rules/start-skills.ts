import type { Day } from "./days";
import {
  type SkillAchievement,
  skillAchievementCreate,
  skillAchievementLevels,
  skillAchievementReach,
} from "./skill-achievement";
import { type Skill, type SkillCatalogue, skillFull } from "./skill-catalogue";
import { skillDeclarationToMark, skillDeclarationToRemove } from "./skill-declaration";
import { newSkillProgress, type SkillProgress } from "./skill-progress";

// Start/Skills.cshtml.cs: the step of the first arrival where a tap declares a skill, and the counts of each skillset.

/** The counts of each skillset, in the order of the tree (also Skills/Tree.cshtml.cs). */
export const skillsModelSkillsets = (catalogue: SkillCatalogue, progress: SkillProgress) =>
  catalogue.skillsets.map(({ key, skills }) => ({
    key,
    achieved: skills.filter((s) => progress.achieved.has(s.key)).length,
    total: skills.length,
    started: skills.filter((s) => progress.started.has(s.key)).length,
  }));

/** What a tap did and changes. */
export interface SkillsModelPost {
  readonly done: "marked" | "removed";
  /** The achievements to add or replace. */
  readonly saved: readonly SkillAchievement[];
  /** The achievements to delete. */
  readonly removed: readonly SkillAchievement[];
  /** How many other skills changed with the tapped one, and how many of them are in another skillset. */
  readonly with: number;
  readonly elsewhere: number;
}

/**
 * A tap on a skill: removes an achieved one with what depends on it, or marks it with what it misses, each at its
 * goal. `achievements` are all the athlete's. Null for a key that is not in the tree.
 */
export function skillsModelPost(
  catalogue: SkillCatalogue,
  achievements: readonly SkillAchievement[],
  key: string,
  today: Day,
  now: string,
  newId: () => string,
): SkillsModelPost | null {
  const tapped = catalogue.byKey.get(key);
  if (!tapped) return null;

  const progress = newSkillProgress(catalogue, skillAchievementLevels(achievements));
  const removing = progress.achieved.has(key);
  const changed = (removing ? skillDeclarationToRemove : skillDeclarationToMark)(catalogue, progress, key);
  const stored = new Map(achievements.map((a) => [a.skillKey, a]));
  const mark = (skill: Skill) => {
    const started = stored.get(skill.key);
    return started
      ? skillAchievementReach(started, skillFull(skill), { achievedOn: today, note: started.note }, now)
      : skillAchievementCreate(skill.key, skillFull(skill), { achievedOn: today, note: null }, now, newId);
  };
  const others = changed.slice(1);
  return {
    done: removing ? "removed" : "marked",
    saved: removing ? [] : changed.map(mark),
    removed: removing ? achievements.filter((a) => changed.some((s) => s.key === a.skillKey)) : [],
    with: others.length,
    elsewhere: others.filter((s) => s.skillset !== tapped.skillset).length,
  };
}

/** A text of the status line: the key of the site's resource and the values of its slots. */
export interface SkillsModelText {
  readonly key:
    | "Start.Skills.Marked"
    | "Start.Skills.Removed"
    | "Start.Skills.RemovedWithOne"
    | "Start.Skills.RemovedWith"
    | "Start.Skills.MarkedWithOne"
    | "Start.Skills.MarkedWithOneElsewhere"
    | "Start.Skills.MarkedWith"
    | "Start.Skills.MarkedWithOneOfThemElsewhere"
    | "Start.Skills.MarkedWithElsewhere";
  readonly slots: readonly string[];
}

/** The status line after a tap; `detail` says which other skills changed with it. */
export function skillsModelStatus(
  tapped: Skill,
  done: SkillsModelPost["done"],
  count: number,
  elsewhere: number,
): { readonly title: SkillsModelText; readonly detail: SkillsModelText | null } {
  const text = (key: SkillsModelText["key"], ...slots: (string | number)[]) => ({ key, slots: slots.map(String) });
  if (done === "removed") {
    const title =
      count === 0
        ? text("Start.Skills.Removed", tapped.name)
        : count === 1
          ? text("Start.Skills.RemovedWithOne", tapped.name)
          : text("Start.Skills.RemovedWith", tapped.name, count);
    return { title, detail: null };
  }

  const title = text("Start.Skills.Marked", tapped.name);
  if (count === 0) return { title, detail: null };
  if (count === 1) {
    return {
      title,
      detail: text(elsewhere === 0 ? "Start.Skills.MarkedWithOne" : "Start.Skills.MarkedWithOneElsewhere"),
    };
  }
  if (elsewhere === 0) return { title, detail: text("Start.Skills.MarkedWith", count) };
  if (elsewhere === 1) return { title, detail: text("Start.Skills.MarkedWithOneOfThemElsewhere", count) };
  return { title, detail: text("Start.Skills.MarkedWithElsewhere", count, elsewhere) };
}
