import { skillCatalogueGet } from "../../src/rules/skill-catalogue";
import { SKILL_MODEL_CHEERS } from "../../src/rules/skill-page";
import { skillTextSliderWords } from "../../src/rules/skill-text";
import skillPagesFr from "../../src/texts/skillPages.fr.json";
import { reader } from "../../src/texts/texts";
import { compare } from "../comparison/compare";
import { skillCatalogue } from "../comparison/made-up";

const text = reader<string>(skillPagesFr);

compare("skill-sliders", ({ key }: { key?: string }) =>
  key === undefined ? SKILL_MODEL_CHEERS : skillTextSliderWords(skillCatalogueGet(skillCatalogue, key), text),
);
