import type { Day } from "./days";
import {
  type SkillAchievement,
  type SkillAchievementError,
  skillAchievementCreate,
  skillAchievementInputValidate,
  skillAchievementReach,
} from "./skill-achievement";
import {
  type Skill,
  type SkillCatalogue,
  type SkillState,
  skillCatalogueGet,
  skillCatalogueLeadsTo,
} from "./skill-catalogue";
import { type SkillProgress, skillProgressLevelOf, skillProgressStateOf } from "./skill-progress";
import { type SkillWords, skillTextFraction, skillTextState } from "./skill-text";

// Skill.cshtml.cs and Remove.cshtml.cs: the page of one skill, where the athlete sets their level with a slider.

/** How many lines « Cheer.1 », « Cheer.2 »... of the texts can follow a raised level: one is drawn each time. */
export const SKILL_MODEL_CHEERS = 12;

/** A skill in the small tree of the page, with where the athlete stands on it. */
export interface SkillModelRow {
  readonly skill: Skill;
  readonly state: SkillState;
  readonly level: number | null;
}

/** What the page of a skill shows; null for a key that is not in the tree. */
export function skillModelLoad(catalogue: SkillCatalogue, progress: SkillProgress, key: string) {
  const skill = catalogue.byKey.get(key);
  if (!skill) return null;
  const row = (other: Skill): SkillModelRow => ({
    skill: other,
    state: skillProgressStateOf(progress, other),
    level: skillProgressLevelOf(progress, other),
  });
  const requires = skill.requires.map((k) => row(skillCatalogueGet(catalogue, k)));
  const leadsTo = skillCatalogueLeadsTo(catalogue, key).map(row);
  return {
    skill,
    state: skillProgressStateOf(progress, skill),
    level: skillProgressLevelOf(progress, skill),
    requires,
    /** The prerequisites not achieved. */
    missing: requires.filter((r) => r.state !== "achieved"),
    leadsTo,
    /** After marking: what became available. */
    unlocked: leadsTo.filter((r) => r.state === "available").map((r) => r.skill),
  };
}

/** The line under the name of a skill: its state, and since when. `date` is the day of the saved level, written. */
export function skillModelStatus(
  skill: Skill,
  state: SkillState,
  level: number | null,
  date: string | null,
  text: SkillWords,
): string {
  const word = skillTextState(skill, state, text);
  if (date === null || level === null) return word;
  return state === "achieved"
    ? text("AchievedOn", date)
    : text("ReachedOn", word, skillTextFraction(skill, level, text), date);
}

/** The position of the slider for a level: 0 for none, else the rank of the highest level of the skill it reaches. */
export const skillModelSavedPosition = (skill: Skill, level: number | null) =>
  level === null ? 0 : skill.levels.filter((l) => l <= level).length;

export type SkillModelPost =
  /** Not a position of the slider. */
  | { readonly outcome: "badPosition" }
  /** « Not yet » on a saved level: ask before removing it. */
  | { readonly outcome: "remove" }
  /** Nothing to save. */
  | { readonly outcome: "unchanged" }
  | { readonly outcome: "errors"; readonly errors: readonly SkillAchievementError[] }
  /** A locked skill: ask once more, with this note. */
  | { readonly outcome: "confirm"; readonly note: string | null }
  /** `raised` when the level went up, which the page announces. */
  | { readonly outcome: "save"; readonly achievement: SkillAchievement; readonly raised: boolean };

/** What saving the slider of `skill` does. `achievement` is the saved one for this skill. */
export function skillModelPost(
  skill: Skill,
  progress: SkillProgress,
  achievement: SkillAchievement | null,
  form: {
    readonly position: number | null;
    readonly date: Day | null;
    readonly note: string | null;
    readonly confirmed: boolean;
  },
  today: Day,
  now: string,
  newId: () => string,
): SkillModelPost {
  const { position } = form;
  if (position === null || position < 0 || position > skill.levels.length) return { outcome: "badPosition" };
  if (position === 0) return { outcome: achievement === null ? "unchanged" : "remove" };

  const { value: input, errors } = skillAchievementInputValidate(form.date, form.note, today);
  if (input === null) return { outcome: "errors", errors };

  // A position from 1 to the number of levels always has one.
  const level = skill.levels[position - 1] as number;
  const saved = skillProgressLevelOf(progress, skill);
  // The saved level sent again with nothing else, such as a double tap: its date and note are kept.
  if (level === saved && input.note === null && input.achievedOn === today) return { outcome: "unchanged" };
  if (skillProgressStateOf(progress, skill) === "locked" && !form.confirmed) {
    return { outcome: "confirm", note: input.note };
  }

  return {
    outcome: "save",
    achievement:
      achievement === null
        ? skillAchievementCreate(skill.key, level, input, now, newId)
        : skillAchievementReach(achievement, level, input, now),
    raised: saved === null || level > saved,
  };
}

/** Before removing the level of a skill: the state it returns to, and whether skills that follow it may lock again. */
export const removeModelFind = (
  catalogue: SkillCatalogue,
  progress: SkillProgress,
  skill: Skill,
): { readonly after: SkillState; readonly hasFollowers: boolean } => ({
  after: skill.requires.every((key) => progress.achieved.has(key)) ? "available" : "locked",
  hasFollowers: progress.achieved.has(skill.key) && skillCatalogueLeadsTo(catalogue, skill.key).length > 0,
});
