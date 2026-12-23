import { figureSprite } from "../design";
import { drawingsOf } from "./drawings";
import { Pictogram } from "./Pictogram";
import type { Skillset } from "./skillset";

export type RenfoType = "base" | "strength" | "transfer";

const drawings = drawingsOf(figureSprite);
const base = '<path class="lp-bar" d="M3 24H45"/><path class="lp-limb" d="M13 17V31M35 17V31"/>';
const strength =
  '<path class="lp-bar" d="M2 24H46"/><path class="lp-limb lp-heavy" d="M11 15V33M16.5 15V33M31.5 15V33M37 15V33"/><path class="lp-prop" d="M6.5 21V27M41.5 21V27"/>';
const underFigure =
  '<path class="lp-bar" d="M1 40H47"/><path class="lp-limb lp-heavy" d="M7.5 34V46M12.5 34V46M35.5 34V46M40.5 34V46"/><path class="lp-prop" d="M3.5 37.6V42.4M44.5 37.6V42.4"/>';

/** The barbell of a type of Renfo: small plates, large ones, or under the figure of its skillset for a transfer. */
export function RenfoTypePictogram({ type, skillset }: { type: RenfoType; skillset: Skillset }) {
  if (type === "base") return <Pictogram drawing={base} />;
  if (type === "strength") return <Pictogram drawing={strength} />;
  const figure = drawings.get(`family-${skillset}`) ?? "";
  return <Pictogram drawing={`<g class="lp-fig" transform="translate(6 0) scale(.75)">${figure}</g>${underFigure}`} />;
}
