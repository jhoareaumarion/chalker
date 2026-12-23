import { skillCatalogueGet } from "../../src/rules/skill-catalogue";
import {
  newSkillProgress,
  skillProgressLevelOf,
  skillProgressNext,
  skillProgressStateAt,
  skillProgressStateOf,
} from "../../src/rules/skill-progress";
import { compare } from "../comparison/compare";
import { skillCatalogue } from "../comparison/made-up";

type Input = { levels: Record<string, number>; order: string[] } | { key: string; reached: number[] };

compare("skill-progresses", (input: Input) => {
  if ("key" in input) {
    const skill = skillCatalogueGet(skillCatalogue, input.key);
    return input.reached.map((level) => skillProgressStateAt(skill, level));
  }
  const progress = newSkillProgress(skillCatalogue, input.levels);
  const skillsets = input.order.flatMap((key) => skillCatalogue.skillsets.filter((f) => f.key === key));
  return {
    achieved: [...progress.achieved],
    started: [...progress.started],
    skills: skillCatalogue.all.map((skill) => ({
      level: skillProgressLevelOf(progress, skill),
      state: skillProgressStateOf(progress, skill),
    })),
    next: skillProgressNext(progress, skillsets)?.key ?? null,
  };
});
