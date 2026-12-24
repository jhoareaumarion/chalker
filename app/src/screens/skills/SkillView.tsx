import { useId } from "react";
import { Card } from "../../components/Card";
import { Icon } from "../../components/Icon";
import { MiniTree, type MiniTreeLink } from "../../components/MiniTree";
import { SkillBadge } from "../../components/SkillBadge";
import { type Skillset, skillsetClass } from "../../components/skillset";
import { frenchDay } from "../../rules/french";
import type { SkillAchievement } from "../../rules/skill-achievement";
import type { SkillCatalogue } from "../../rules/skill-catalogue";
import { type SkillModelRow, skillModelLoad, skillModelStatus } from "../../rules/skill-page";
import type { SkillProgress } from "../../rules/skill-progress";
import { skillTextLongGoal, skillTextSet, skillTextState } from "../../rules/skill-text";
import { common, skillsetName } from "../../texts/texts";
import { drawnState, skillPageTexts as texts } from "./texts";

export interface SkillViewProps {
  catalogue: SkillCatalogue;
  progress: SkillProgress;
  /** The key of a skill of the catalogue. */
  skill: string;
  /** The saved level of this skill, with its date and note. */
  achievement: SkillAchievement | null;
}

/** Skill.cshtml: one skill, the athlete's state, what comes before and after it. Setting a level comes with M53. */
export function SkillView({ catalogue, progress, skill: key, achievement }: SkillViewProps) {
  const supportId = useId();
  const mineId = useId();
  const model = skillModelLoad(catalogue, progress, key);
  if (!model) return null;
  const { skill, state, level, requires, leadsTo } = model;
  const skillset = skill.skillset as Skillset;
  const date = achievement && frenchDay(achievement.achievedOn, "d MMMM yyyy");
  const best = (value: number | null) =>
    value !== null && value < (skill.levels.at(-1) ?? 0) ? { level: String(value) } : {};
  const link = (row: SkillModelRow): MiniTreeLink => ({
    href: `#/skills/${row.skill.key}`,
    name: row.skill.name,
    state: drawnState(row.state),
    word: skillTextState(row.skill, row.state, texts),
    skillset: row.skill.skillset as Skillset,
    ...((row.state === "firstRep" || row.state === "inProgress") && { level: String(row.level) }),
    ...(row.skill.skillset !== skill.skillset && { from: skillsetName(row.skill.skillset) }),
  });
  return (
    <div className="stack-lg">
      <div className={`stack-sm ${skillsetClass(skillset)}`}>
        <a className="text-link" href={`#/skills/tree/${skillset}`}>
          <Icon name="i-back" small /> {common("Nav.Skills")}
        </a>
        <p className="eyebrow">{skillsetName(skillset)}</p>
        <h1>{skill.name}</h1>
        <p className={`state is-${drawnState(state)}`}>
          <SkillBadge state={drawnState(state)} {...best(level)} /> {skillModelStatus(skill, state, level, date, texts)}
        </p>
        {skill.goal && (
          <p className="goal">
            {texts("Goal.Label")}
            {"\u00a0: "}
            <strong className="num">{skillTextLongGoal(skill.goal, texts)}</strong>
          </p>
        )}
      </div>
      <MiniTree
        skill={{ name: skill.name, state: drawnState(state), skillset, ...best(level) }}
        requires={requires.map(link)}
        leadsTo={leadsTo.map(link)}
      />
      {skill.supportedBy.length > 0 && (
        <Card gap="md" labelledBy={supportId}>
          <h2 id={supportId} className="eyebrow">
            {texts("Support.Title")}
          </h2>
          <ul>
            {skill.supportedBy.map(({ movement }) => (
              <li key={movement}>{movement}</li>
            ))}
          </ul>
        </Card>
      )}
      {achievement && level !== null && (
        <Card gap="md" labelledBy={mineId}>
          <h2 id={mineId} className="eyebrow">
            {texts("Mine.Title")}
          </h2>
          <dl className="dl">
            <dt>{texts("Field.Level")}</dt>
            <dd>{texts("Level.Words", skillTextSet(skill, level, texts), skillTextState(skill, state, texts))}</dd>
            <dt>{texts("Field.AchievedOn")}</dt>
            <dd>{date}</dd>
            <dt>{texts("Field.Note")}</dt>
            <dd>{achievement.note ?? <span className="muted">{texts("Note.None")}</span>}</dd>
          </dl>
        </Card>
      )}
    </div>
  );
}
