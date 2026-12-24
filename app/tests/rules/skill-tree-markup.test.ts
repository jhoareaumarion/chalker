import { expect, it } from "vitest";
import { newSkillProgress } from "../../src/rules/skill-progress";
import {
  skillTreeCounts,
  skillTreeMarkupAll,
  skillTreeMarkupSkillset,
  skillTreeMarkupWrap,
} from "../../src/rules/skill-tree-markup";
import skillPages from "../../src/texts/skillPages.fr.json";
import skillsets from "../../src/texts/skillsets.fr.json";
import { reader } from "../../src/texts/texts";
import { compare } from "../comparison/compare";
import { skillCatalogue as skills } from "../comparison/made-up";

const texts = reader<string>({
  ...skillPages,
  ...Object.fromEntries(Object.entries(skillsets).map(([key, name]) => [`Skillset.${key}`, name])),
});

compare("skill-tree-markups", (input: { levels?: Record<string, number>; names?: string[] }) => {
  if (input.names) return input.names.map(skillTreeMarkupWrap);
  const progress = newSkillProgress(skills, input.levels ?? {});
  return {
    skillsets: skills.skillsets.map(({ key }) => skillTreeMarkupSkillset(skills, progress, key, texts)),
    all: skillTreeMarkupAll(skills, progress, texts),
  };
});

it("counts the achieved and the started skills of each skillset", () => {
  const progress = newSkillProgress(skills, { "ring-row": 1000, "box-pull-up": 1 });

  expect(skillTreeCounts(skills, progress)[0]).toMatchObject({ key: "pulling", achieved: 1, started: 1 });
});
