import type { StepsCardText } from "../../rules/steps-card";
import correct from "../../texts/correct.fr.json";
import { reader } from "../../texts/texts";
import { words } from "../entry/source";

/** The texts of the correction and of the deletion of a session, by the keys of the site. */
export const correctTexts = reader(correct);

export const cardWords: StepsCardText = { ...words, card: correctTexts };
