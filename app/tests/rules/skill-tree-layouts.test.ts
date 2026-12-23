import { newSkillCatalogue, type Skillset } from "../../src/rules/skill-catalogue";
import {
  skillTreeLayoutProblems,
  skillTreeLayoutRanks,
  skillTreeLayoutSkillset,
} from "../../src/rules/skill-tree-layout";
import { compare } from "../comparison/compare";

compare("skill-tree-layouts", ({ skillsets }: { skillsets: Skillset[] }) => {
  const catalogue = newSkillCatalogue(skillsets);
  return {
    drawings: skillsets.map(({ key }) => {
      const { nodes, links } = skillTreeLayoutSkillset(catalogue, key);
      return {
        nodes: nodes.map(({ skill, column, row, isReference }) => ({ key: skill.key, column, row, isReference })),
        links,
      };
    }),
    ranks: skillTreeLayoutRanks(catalogue),
    problems: skillTreeLayoutProblems(catalogue),
  };
});
