import type { ReactNode } from "react";
import { classes } from "./classes";
import { type Skillset, skillsetClass } from "./skillset";

export interface PicksProps {
  /** Two on a line; "three": three; "movements": three, smaller; "row": one line, swiped; "lifts": one line, smaller. */
  look?: keyof typeof looks;
  /** Gives them the colour of their skillset. */
  skillset?: Skillset;
  labelledBy?: string;
  /** Pick, PickLink or LevelTile elements. */
  children: ReactNode;
}

const looks = {
  three: "picks picks-3",
  movements: "picks picks-3 lift-picks",
  row: "pick-carousel",
  lifts: "pick-carousel lift-picks",
};

/** Tiles to choose from. */
export function Picks({ look, skillset, labelledBy, children }: PicksProps) {
  return (
    <ul className={classes(look ? looks[look] : "picks", skillsetClass(skillset))} aria-labelledby={labelledBy}>
      {children}
    </ul>
  );
}
