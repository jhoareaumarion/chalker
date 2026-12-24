import type { SkillState } from "../../components/skillState";
import type { SkillState as RuleState } from "../../rules/skill-catalogue";
import skillPagesFr from "../../texts/skillPages.fr.json";
import { reader, skillsetName } from "../../texts/texts";

const own = reader<string>(skillPagesFr);

/** The texts of the pages of the skills, by the keys of the site, as the rules take them. */
export const skillPageTexts = (key: string, ...slots: string[]): string =>
  key.startsWith("Skillset.") ? skillsetName(key.slice("Skillset.".length)) : own(key, ...slots);

/** The name the components give to a state of the rules. */
export const drawnState = (state: RuleState): SkillState =>
  state === "firstRep" ? "first" : state === "inProgress" ? "progress" : state;
