import type { Decimal } from "../../rules/decimal";
import { frenchNumber } from "../../rules/french";
import homeFr from "../../texts/home.fr.json";
import musclesFr from "../../texts/muscles.fr.json";
import skillPagesFr from "../../texts/skillPages.fr.json";
import stepsFr from "../../texts/steps.fr.json";
import { reader } from "../../texts/texts";

export const texts = reader(homeFr);
export const muscleTexts = reader(musclesFr);
export const skillPageTexts = reader(skillPagesFr);
export const stepsTexts = reader(stepsFr);

export const kilograms = (load: Decimal) => frenchNumber(load, "0.##");
