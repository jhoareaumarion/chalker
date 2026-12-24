import { catalogues } from "../catalogues";
import { athleteMoveSkillset } from "../rules/athlete";
import type { Day } from "../rules/days";
import {
  type SkillAchievement,
  type SkillAchievementError,
  skillAchievementCorrect,
  skillAchievementInputValidate,
  skillAchievementLevels,
} from "../rules/skill-achievement";
import { skillCatalogueGet } from "../rules/skill-catalogue";
import { type SkillModelPost, skillModelPost } from "../rules/skill-page";
import { newSkillProgress, type SkillProgress } from "../rules/skill-progress";
import { type Database, remove, save } from "../storage/database";
import { newId } from "../storage/ids";
import { achievements, athletes } from "../storage/tables";
import { allAchievements, shared } from "./shared";

/** Where the athlete stands on the tree. */
export const theSkillProgress: (data: Database) => Promise<SkillProgress> = shared(async (data) =>
  newSkillProgress(catalogues.skills, skillAchievementLevels(await allAchievements(data))),
);

const achievementOf = async (data: Database, key: string): Promise<SkillAchievement | null> =>
  (await allAchievements(data)).find((a) => a.skillKey === key) ?? null;

/** What the pages of one skill read; the key may be of no skill. */
export async function readSkill(data: Database, key: string) {
  return { key, progress: await theSkillProgress(data), achievement: await achievementOf(data, key) };
}

/** What the slider of a skill sends: Skill.cshtml.cs. It writes only when the outcome is « save ». */
export async function saveSkillLevel(
  data: Database,
  key: string,
  form: Parameters<typeof skillModelPost>[3],
  today: Day,
  now: string,
): Promise<SkillModelPost> {
  const skill = skillCatalogueGet(catalogues.skills, key);
  const [progress, achievement] = [await theSkillProgress(data), await achievementOf(data, key)];
  const post = skillModelPost(skill, progress, achievement, form, today, now, newId);
  if (post.outcome === "save") await data.write(save(achievements, post.achievement));
  return post;
}

/** Another date or note for the saved level (Edit.cshtml.cs): the errors of a form it refused, else none. */
export async function correctSkill(
  data: Database,
  key: string,
  date: Day | null,
  note: string,
  today: Day,
  now: string,
): Promise<readonly SkillAchievementError[]> {
  const { value, errors } = skillAchievementInputValidate(date, note, today);
  const achievement = await achievementOf(data, key);
  if (value && achievement) {
    await data.write(save(achievements, skillAchievementCorrect(achievement, value, now)));
  }
  return errors;
}

/** Clears the level of a skill; the states that follow from it are derived, nothing else changes. */
export async function removeSkill(data: Database, key: string): Promise<void> {
  const achievement = await achievementOf(data, key);
  if (achievement) await data.write(remove(achievements, achievement.id));
}

/** A skillset one place up (-1) or down (1): Order.cshtml.cs. */
export async function moveSkillset(data: Database, key: string, step: number): Promise<void> {
  const moved = athleteMoveSkillset(await data.athlete(), catalogues.skills.skillsets, key, step);
  if (moved) await data.write(save(athletes, moved));
}
