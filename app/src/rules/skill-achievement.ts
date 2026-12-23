import type { Day } from "./days";
import { trim } from "./strings";

// SkillAchievement.cs: the level an athlete reached on a skill, and the form of its date and note.

export const SKILL_ACHIEVEMENT_KEY_MAX_LENGTH = 64;

export const SKILL_ACHIEVEMENT_NOTE_MAX_LENGTH = 300;

/** Only the current level is kept, with its date and note. The skill is referred to by its catalogue key. */
export interface SkillAchievement {
  readonly id: string;
  readonly skillKey: string;
  /** The best unbroken set, in the unit of the skill's goal. */
  readonly level: number;
  /** The date the current level was reached. */
  readonly achievedOn: Day;
  readonly note: string | null;
  readonly createdAt: string;
  readonly updatedAt: string;
}

/** What can be wrong with the form of an achievement. Codes, not sentences: the screen picks the French text. */
export type SkillAchievementError = "dateRequired" | "dateInFuture" | "noteTooLong";

/** A form without an error. */
export interface SkillAchievementInputValid {
  readonly achievedOn: Day;
  readonly note: string | null;
}

// What `ReplaceLineEndings` of C# takes for a line break.
const LINE_ENDING = /\r\n|[\n\f\r\u0085\u2028\u2029]/g;

/** A date not after `today` and a note of up to 300 characters: the values, or null with every error. */
export function skillAchievementInputValidate(
  achievedOn: Day | null,
  note: string | null,
  today: Day,
): { readonly value: SkillAchievementInputValid | null; readonly errors: readonly SkillAchievementError[] } {
  const errors: SkillAchievementError[] = [];
  if (achievedOn === null) errors.push("dateRequired");
  else if (achievedOn > today) errors.push("dateInFuture");

  // A browser posts a line break as two characters and counts it as one.
  const text = note === null || trim(note) === "" ? null : trim(note.replace(LINE_ENDING, "\n"));
  if (text !== null && text.length > SKILL_ACHIEVEMENT_NOTE_MAX_LENGTH) errors.push("noteTooLong");

  return errors.length > 0 || achievedOn === null
    ? { value: null, errors }
    : { value: { achievedOn, note: text }, errors };
}

/** An achievement from a valid form. */
export const skillAchievementCreate = (
  skillKey: string,
  level: number,
  input: SkillAchievementInputValid,
  now: string,
  newId: () => string,
): SkillAchievement => ({
  id: newId(),
  skillKey,
  level,
  achievedOn: input.achievedOn,
  note: input.note,
  createdAt: now,
  updatedAt: now,
});

/** The achievement with another date or note. */
export const skillAchievementCorrect = (
  achievement: SkillAchievement,
  input: SkillAchievementInputValid,
  now: string,
): SkillAchievement => ({ ...achievement, achievedOn: input.achievedOn, note: input.note, updatedAt: now });

/** Another level replaces the current one, with its own date and note. */
export const skillAchievementReach = (
  achievement: SkillAchievement,
  level: number,
  input: SkillAchievementInputValid,
  now: string,
): SkillAchievement => ({ ...skillAchievementCorrect(achievement, input, now), level });

/** The level of each skill by its key, what `newSkillProgress` takes (SkillProgressQueries.cs). */
export const skillAchievementLevels = (achievements: readonly SkillAchievement[]): Readonly<Record<string, number>> =>
  Object.fromEntries(achievements.map((a) => [a.skillKey, a.level]));
