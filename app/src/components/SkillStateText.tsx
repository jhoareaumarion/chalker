import { componentTexts } from "../texts/texts";
import type { SkillState } from "./skillState";

/** The state of a skill in a word, at the end of a row. */
export function SkillStateText({ state }: { state: SkillState }) {
  return <span className={`state is-${state}`}>{componentTexts(`Skill.State.${state}`)}</span>;
}
