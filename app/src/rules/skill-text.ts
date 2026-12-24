import { type Skill, type SkillGoal, type SkillState, skillFull } from "./skill-catalogue";
import { skillProgressStateAt } from "./skill-progress";

// SkillLevelText.cs and SkillGoalText.cs: how a level and a goal of a skill are written, with the texts of `Skills`.

/** A text of the site by its key, its slots filled. */
export type SkillWords = (key: string, ...slots: string[]) => string;

/** A text about the first level, in the words of the skill's unit. */
export function skillTextFirstLevel(key: string, skill: Skill, text: SkillWords): string {
  const unit = skill.goal?.unit;
  return unit === "seconds" || unit === "metres" || unit === "climbs"
    ? text(`${key}.${unit.slice(0, 1).toUpperCase()}${unit.slice(1)}`)
    : text(key);
}

/** The word of a state. The first level of a hold, a walk or a climb is not a « rep ». */
export const skillTextState = (skill: Skill, state: SkillState, text: SkillWords): string =>
  state === "firstRep"
    ? skillTextFirstLevel("State.FirstRep", skill, text)
    : text(`State.${state.slice(0, 1).toUpperCase()}${state.slice(1)}`);

const goalText = (length: "Short" | "Long", goal: SkillGoal, text: SkillWords) => {
  const unit = `${goal.unit.slice(0, 1).toUpperCase()}${goal.unit.slice(1)}`;
  return text(`Goal.${length}.${unit}.${goal.amount === 1 ? "One" : "Other"}`, String(goal.amount));
};

/** A goal as written on a node of the tree. */
export const skillTextShortGoal = (goal: SkillGoal, text: SkillWords) => goalText("Short", goal, text);

/** A goal as written on the page of its skill. */
export const skillTextLongGoal = (goal: SkillGoal, text: SkillWords) => goalText("Long", goal, text);

/** A set of this skill: « 5 reps », « 10 s ». */
export const skillTextSet = (skill: Skill, level: number, text: SkillWords) =>
  skillTextShortGoal({ amount: level, unit: skill.goal?.unit ?? "reps" }, text);

/** The best set against the goal: « 5/10 reps ». */
export const skillTextFraction = (skill: Skill, level: number, text: SkillWords) =>
  `${level}/${skillTextSet(skill, skillFull(skill), text)}`;

/** Where the athlete stands on a skill, in a choice: « En progrès · 5/10 ». */
export const skillTextStanding = (skill: Skill, state: SkillState, level: number | null, text: SkillWords) =>
  `${skillTextState(skill, state, text)}${level === null ? "" : ` · ${level}/${skillFull(skill)}`}`;

/** What the slider of a skill says at each of its positions, « Pas encore » first. */
export const skillTextSliderWords = (skill: Skill, text: SkillWords): string[] => [
  text("Level.None"),
  ...skill.levels.map((level) =>
    text(
      "Level.Words",
      skillTextState(skill, skillProgressStateAt(skill, level), text),
      skillTextSet(skill, level, text),
    ),
  ),
];
