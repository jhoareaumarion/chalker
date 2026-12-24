import type { ReactNode } from "react";
import { EffortPill, type EffortPillProps } from "./EffortPill";
import { FigurePictogram } from "./FigurePictogram";

export interface MovementTileProps {
  /** « Back squat ». */
  movement: string;
  /** How it is written, when it is not its name alone: a ChangedValue. */
  name?: ReactNode;
  /** « 1 × 3 », and what goes with it. */
  scheme: ReactNode;
  effort?: EffortPillProps | undefined;
  /** Drawn in place of the figure of the movement: a LiftPictogram. */
  picture?: ReactNode;
  /** Under it all: « Cible ». */
  tag?: ReactNode;
}

/** A movement of a part, small: an item of TileRow. */
export function MovementTile({ movement, name = movement, scheme, effort, picture, tag }: MovementTileProps) {
  return (
    <li className="tile">
      {picture ?? <FigurePictogram movement={movement} />}
      <span className="tile-name">{name}</span>
      <span className="tile-scheme num">{scheme}</span>
      {effort && <EffortPill {...effort} />}
      {tag}
    </li>
  );
}
