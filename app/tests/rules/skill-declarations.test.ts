import { describe, expect, it } from "vitest";
import { newSkillCatalogue, type Skill } from "../../src/rules/skill-catalogue";
import { skillDeclarationToMark, skillDeclarationToRemove } from "../../src/rules/skill-declaration";
import { newSkillProgress } from "../../src/rules/skill-progress";
import { compare } from "../comparison/compare";
import { skillCatalogue } from "../comparison/made-up";

compare("skill-declarations", ({ levels }: { levels: Record<string, number> }) => {
  const progress = newSkillProgress(skillCatalogue, levels);
  const keys = (skills: Skill[]) => skills.map((s) => s.key);
  return skillCatalogue.all.map(({ key }) => ({
    key,
    mark: keys(skillDeclarationToMark(skillCatalogue, progress, key)),
    remove: keys(skillDeclarationToRemove(skillCatalogue, progress, key)),
  }));
});

describe("a key that is not in the tree", () => {
  const catalogue = newSkillCatalogue([]);
  const progress = newSkillProgress(catalogue, {});

  it("cannot be marked, and removes nothing", () => {
    expect(() => skillDeclarationToMark(catalogue, progress, "gone")).toThrow(RangeError);
    expect(skillDeclarationToRemove(catalogue, progress, "gone")).toEqual([]);
  });
});
