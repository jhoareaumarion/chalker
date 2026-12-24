import type { ReactNode } from "react";
import { FigurePictogram } from "../../components/FigurePictogram";
import { SkillsetPictogram } from "../../components/SkillsetPictogram";
import { proposalTexts } from "../entry/proposal";
import { LIFTS_CHOICE, PR_CHOICE, RENFO_CHOICE } from "../plan/addresses";

/** A kind of session that Chalker prepares. */
export interface Proposed {
  /** The address of its page. */
  readonly href: string;
  readonly name: string;
  readonly note: string;
  /** A FigurePictogram or a SkillsetPictogram. */
  readonly picture: ReactNode;
}

/** « Séance proposée » of « Quel type de séance ? », in the order of the site: Renfo Haltéro, Renfo Skill, PR. */
export const proposed: readonly Proposed[] = [
  {
    href: `#${LIFTS_CHOICE}`,
    name: proposalTexts("Choose.Lifts"),
    note: proposalTexts("Choose.Lifts.Hint"),
    picture: <FigurePictogram movement="Deadlift" />,
  },
  {
    href: `#${RENFO_CHOICE}`,
    name: proposalTexts("Choose.Skill"),
    note: proposalTexts("Choose.Skill.Hint"),
    picture: <SkillsetPictogram skillset="pulling" />,
  },
  {
    href: `#${PR_CHOICE}`,
    name: proposalTexts("Choose.Pr"),
    note: proposalTexts("Choose.Pr.Hint"),
    picture: <FigurePictogram movement="Snatch" />,
  },
];
