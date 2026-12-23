import { figureSprite } from "../design";
import { drawingsOf, slugOf } from "./drawings";
import { Pictogram } from "./Pictogram";

const drawings = drawingsOf(figureSprite);

/** The stick figure of a movement or a skill, by its name: « Pull-up ». A standing figure when it has none. */
export function FigurePictogram({ movement }: { movement: string }) {
  return <Pictogram drawing={drawings.get(slugOf(movement)) ?? drawings.get("neutral") ?? ""} />;
}
