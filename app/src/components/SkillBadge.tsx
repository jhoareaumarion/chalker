import { Icon } from "./Icon";
import { type SkillState, skillStateIcons } from "./skillState";

/**
 * The state of a skill in a disc, beside its word. `level` is the best set, shown once the skill is started: « 5 ».
 */
export function SkillBadge({ state, level }: { state: SkillState; level?: string }) {
  const icon = skillStateIcons[state];
  return (
    <span className={`state-badge is-${state}`}>
      {icon ? <Icon name={icon} small /> : <span className="lv-num">{level}</span>}
    </span>
  );
}
