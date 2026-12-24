import type { ReactNode } from "react";
import { SkillsetPictogram } from "../../components/SkillsetPictogram";
import { proposalTexts } from "../entry/proposal";
import { RENFO_CHOICE } from "../plan/addresses";

/** A kind of session that Chalker prepares. */
export interface Proposed {
  /** The address of its page. */
  readonly href: string;
  readonly name: string;
  readonly note: string;
  /** A FigurePictogram or a SkillsetPictogram. */
  readonly picture: ReactNode;
}

/**
 * « Séance proposée » of « Quel type de séance ? », in the order of the site: Renfo Haltéro (#1118), Renfo Skill, PR
 * (#1118). A kind adds itself here once its page exists; the section shows with the first one.
 */
export const proposed: readonly Proposed[] = [
  {
    href: `#${RENFO_CHOICE}`,
    name: proposalTexts("Choose.Skill"),
    note: proposalTexts("Choose.Skill.Hint"),
    picture: <SkillsetPictogram skillset="pulling" />,
  },
];
