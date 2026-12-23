import { componentTexts } from "../texts/texts";
import { SkillBadge } from "./SkillBadge";
import type { SkillState } from "./skillState";

const states: readonly [SkillState, string?][] = [
  ["locked"],
  ["available"],
  ["first", "1"],
  ["progress", "5"],
  ["achieved"],
];

/** The five states of a skill, each with its word. */
export function SkillLegend() {
  return (
    <ul className="legend" aria-label={componentTexts("Skill.Legend")}>
      {states.map(([state, level = ""]) => (
        <li key={state} className={`state is-${state}`}>
          <SkillBadge state={state} level={level} /> {componentTexts(`Skill.State.${state}`)}
        </li>
      ))}
    </ul>
  );
}
