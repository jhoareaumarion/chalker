import { catalogues } from "../catalogues";
import { newSkillProgress, type SkillProgress } from "../rules/skill-progress";
import type { Database } from "../storage/database";
import { allAchievements, shared } from "./shared";

/** Where the athlete stands on the tree. */
export const theSkillProgress: (data: Database) => Promise<SkillProgress> = shared(async (data) =>
  newSkillProgress(
    catalogues.skills,
    Object.fromEntries((await allAchievements(data)).map(({ skillKey, level }) => [skillKey, level])),
  ),
);
