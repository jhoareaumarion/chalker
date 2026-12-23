import { figureSprite } from "../design";
import { drawingsOf } from "./drawings";
import { Pictogram } from "./Pictogram";
import type { Skillset } from "./skillset";

const drawings = drawingsOf(figureSprite);

/** The stick figure of a skillset. */
export function SkillsetPictogram({ skillset }: { skillset: Skillset }) {
  return <Pictogram drawing={drawings.get(`family-${skillset}`) ?? ""} />;
}
