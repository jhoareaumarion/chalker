import { liftSprite } from "../design";
import { drawingsOf, slugOf } from "./drawings";
import { Pictogram } from "./Pictogram";

const drawings = drawingsOf(liftSprite);

/** The key position of a lift of the catalogue, by its name: « Back squat ». Nothing for a lift the athletes added. */
export function LiftPictogram({ lift }: { lift: string }) {
  const drawing = drawings.get(slugOf(lift));
  return drawing && <Pictogram drawing={drawing} />;
}
