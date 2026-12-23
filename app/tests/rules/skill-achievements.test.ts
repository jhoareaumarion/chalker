import { describe, expect, it } from "vitest";
import {
  SKILL_ACHIEVEMENT_KEY_MAX_LENGTH,
  SKILL_ACHIEVEMENT_NOTE_MAX_LENGTH,
  type SkillAchievement,
  type SkillAchievementInputValid,
  skillAchievementCorrect,
  skillAchievementCreate,
  skillAchievementInputValidate,
  skillAchievementLevels,
  skillAchievementReach,
} from "../../src/rules/skill-achievement";
import { compare } from "../comparison/compare";
import { CREATED, newId } from "../comparison/made-up";

interface Input {
  achievedOn?: string | null;
  note?: string | null;
  today?: string;
  skillKey?: string;
  achievement?: SkillAchievement;
  level?: number;
  input?: SkillAchievementInputValid;
  now?: string;
}

compare("skill-achievements", ({ achievedOn, note, today, skillKey, achievement, level, input, now }: Input) => {
  if (today !== undefined) return skillAchievementInputValidate(achievedOn ?? null, note ?? null, today);
  if (input === undefined || now === undefined) {
    return { key: SKILL_ACHIEVEMENT_KEY_MAX_LENGTH, note: SKILL_ACHIEVEMENT_NOTE_MAX_LENGTH };
  }
  if (achievement === undefined) return skillAchievementCreate(skillKey ?? "", level ?? 0, input, now, newId);
  return level === undefined
    ? skillAchievementCorrect(achievement, input, now)
    : skillAchievementReach(achievement, level, input, now);
});

describe("skillAchievementLevels", () => {
  it("gives the level of each skill by its key", () => {
    const of = (skillKey: string, level: number) =>
      skillAchievementCreate(skillKey, level, { achievedOn: "2026-12-12", note: null }, CREATED, newId);

    expect(skillAchievementLevels([of("ring-row", 5), of("push-up", 1)])).toEqual({ "ring-row": 5, "push-up": 1 });
    expect(skillAchievementLevels([])).toEqual({});
  });
});
