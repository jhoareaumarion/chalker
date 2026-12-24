import { classes } from "./classes";
import { Gauge, type GaugeCell } from "./Gauge";
import { Icon } from "./Icon";
import { StretchedLink } from "./StretchedLink";
import { type Skillset, skillsetClass } from "./skillset";

export interface SkillsTileProps {
  href: string;
  /** « Skills ». */
  label: string;
  /** The whole tile in words, for a screen reader. */
  name: string;
  /** « 18 / 34 ». */
  value: string;
  /** The next skill; none once they are all achieved. */
  next?: {
    /** « Strict pull-up ». */
    skill: string;
    skillset: Skillset;
    /** Its levels, once it is started. */
    levels?: readonly GaugeCell[];
  };
  /** « Tirage · 3/5 reps »; none once they are all achieved. */
  note?: string | undefined;
}

/** The skill to work on next: an item of a <ul className="kpi-grid">. */
export function SkillsTile({ href, label, name, value, next, note }: SkillsTileProps) {
  return (
    <li className={classes("card card-link kpi", skillsetClass(next?.skillset))}>
      <h3 className="kpi-label">
        <StretchedLink href={href} name={name}>
          {label}
        </StretchedLink>
        <Icon name="i-chevron" className="kpi-chev" />
      </h3>
      <p className="kpi-value num">{value}</p>
      {next && (
        <p className="prog-next-skill">
          <span aria-hidden="true">{"→"}</span> {next.skill}
        </p>
      )}
      {next?.levels && <Gauge look="skill" cells={next.levels} />}
      {note && <p className="kpi-sub small muted num">{note}</p>}
    </li>
  );
}
