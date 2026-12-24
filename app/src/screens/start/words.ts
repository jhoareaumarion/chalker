import startFr from "../../texts/start.fr.json";
import { reader } from "../../texts/texts";

export const startTexts = reader(startFr);

/** « {0} max » or « {0} maxes ». */
export const counted = (
  one: "Level.Maxes.One" | "Ready.Maxes.One",
  other: "Level.Maxes.Other" | "Ready.Maxes.Other",
  count: number,
) => startTexts(count > 1 ? other : one, String(count));
