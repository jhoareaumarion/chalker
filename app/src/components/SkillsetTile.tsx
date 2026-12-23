import { ProgressBar } from "./ProgressBar";
import { SkillsetPictogram } from "./SkillsetPictogram";
import { type Skillset, skillsetClass } from "./skillset";

export interface SkillsetTileProps {
  skillset: Skillset;
  /** « Tirage ». */
  name: string;
  achieved: number;
  total: number;
  /** « 10 sur 13 ». */
  count: string;
  /** For a screen reader: « Tirage : 10 skills acquis sur 13 ». */
  label: string;
}

/** A skillset and how much of it is achieved: an item of Picks. */
export function SkillsetTile({ skillset, name, achieved, total, count, label }: SkillsetTileProps) {
  return (
    <li className={skillsetClass(skillset)}>
      <div className="card level-tile">
        <SkillsetPictogram skillset={skillset} />
        <span className="level-tile-name">{name}</span>
        <ProgressBar value={achieved} max={total} name={label} />
        <span className="level-tile-count num" aria-hidden="true">
          {count}
        </span>
      </div>
    </li>
  );
}
