import { useId } from "react";
import { componentTexts, skillTexts } from "../texts/texts";
import { classes } from "./classes";
import { SkillBadge } from "./SkillBadge";
import type { SkillState } from "./skillState";
import { type Skillset, skillsetClass } from "./skillset";

export interface MiniTreeSkill {
  /** « Ring dip ». */
  name: string;
  state: SkillState;
  /** Its best set, once it is started: « 5 ». */
  level?: string;
  skillset: Skillset;
  /** The word of its state, when the skill has its own: « 1er palier » for a hold. */
  word?: string;
}

export interface MiniTreeLink extends MiniTreeSkill {
  href: string;
  /** The name of its skillset, when it is not the one of the page: « Tirage ». */
  from?: string;
}

export interface MiniTreeProps {
  skill: MiniTreeSkill;
  requires: readonly MiniTreeLink[];
  leadsTo: readonly MiniTreeLink[];
}

/** Where a skill sits: what it needs, itself, what it leads to. A line is dashed while what it starts from is not achieved. */
export function MiniTree({ skill, requires, leadsTo }: MiniTreeProps) {
  const id = useId();
  const achieved = skill.state === "achieved";
  const missing = requires.some(({ state }) => state !== "achieved");
  return (
    <section className="mini-tree" aria-label={skillTexts("Tree")}>
      <h2 className="mt-head pre" id={`${id}-pre`}>
        {skillTexts("Requires")}
      </h2>
      <h2 className="mt-head next" id={`${id}-next`}>
        {skillTexts("LeadsTo")}
      </h2>
      {requires.length === 0 ? (
        <p className="mt-empty pre">{skillTexts("Requires.None")}</p>
      ) : (
        <ul className="mt-col pre" aria-labelledby={`${id}-pre`}>
          {requires.map((link) => (
            <Node key={link.href} link={link} pending={link.state !== "achieved"} />
          ))}
        </ul>
      )}
      <div
        className={classes(
          "mt-self-wrap",
          requires.length === 0 ? "no-pre" : missing && "pre-pending",
          leadsTo.length === 0 ? "no-next" : !achieved && "next-pending",
        )}
      >
        <div className={classes("mt-node mt-self", `is-${skill.state}`, skillsetClass(skill.skillset))}>
          <SkillBadge state={skill.state} {...(skill.level && { level: skill.level })} />
          <span className="mt-name">{skill.name}</span>
        </div>
      </div>
      {leadsTo.length === 0 ? (
        <p className="mt-empty next">{skillTexts("LeadsTo.None")}</p>
      ) : (
        <ul className={classes("mt-col next", !achieved && "is-pending")} aria-labelledby={`${id}-next`}>
          {leadsTo.map((link) => (
            <Node key={link.href} link={link} pending={false} />
          ))}
        </ul>
      )}
    </section>
  );
}

function Node({ link, pending }: { link: MiniTreeLink; pending: boolean }) {
  const { href, name, state, level, skillset, from, word = componentTexts(`Skill.State.${state}`) } = link;
  return (
    <li className={classes(skillsetClass(skillset), pending && "is-pending")}>
      <span className="mt-v" />
      <a className={`mt-node is-${state}`} href={href}>
        <SkillBadge state={state} {...(level && { level })} />
        <span className="mt-name">{name}</span>
        {from && <span className="mt-fam">{from}</span>}
        <span className="visually-hidden">{`, ${word}`}</span>
      </a>
    </li>
  );
}
