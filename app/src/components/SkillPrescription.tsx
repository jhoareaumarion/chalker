import type { ReactNode } from "react";
import { type Skillset, skillsetClass } from "./skillset";

export interface SkillPrescriptionProps {
  picture: ReactNode;
  skillset: Skillset;
  /** « Ring row ». */
  skill: string;
  /** « Force ». */
  type: string;
  /** « 5 × 5 ». */
  count?: string;
  /** « · proposé ». */
  note?: string;
}

/** A skill of a Renfo and how it is worked: an item of a <ul className="card stack-sm">. */
export function SkillPrescription({ picture, skillset, skill, type, count, note }: SkillPrescriptionProps) {
  return (
    <li className={`renfo-type ${skillsetClass(skillset)}`}>
      {picture}
      <div>
        <p className="label">{skill}</p>
        <p>
          <strong>{type}</strong>
          {count && (
            <>
              {" "}
              <span className="count">{count}</span>
            </>
          )}
          {note && (
            <>
              {" "}
              <span className="muted small">{note}</span>
            </>
          )}
        </p>
      </div>
    </li>
  );
}
