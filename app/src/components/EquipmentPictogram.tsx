import { equipmentSprite } from "../design";
import { drawingsOf } from "./drawings";
import { Pictogram } from "./Pictogram";

const drawings = drawingsOf(equipmentSprite);

export type Equipment =
  | "barbell"
  | "dumbbell"
  | "kettlebell"
  | "box"
  | "rings"
  | "pull-up-bar"
  | "light-band"
  | "medium-band"
  | "heavy-band"
  | "wall"
  | "wall-ball-target"
  | "rower"
  | "ski-erg"
  | "bike-erg"
  | "echo-bike"
  | "jump-rope"
  | "pvc-pipe";

/** What a session needs, drawn. */
export function EquipmentPictogram({ equipment }: { equipment: Equipment }) {
  return <Pictogram drawing={drawings.get(equipment) ?? ""} />;
}
