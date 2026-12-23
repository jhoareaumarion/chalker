import { useId } from "react";
import { trainingTexts } from "../texts/texts";
import { FigurePictogram } from "./FigurePictogram";
import { NumberInput } from "./NumberInput";

export interface EntryTileProps {
  /** « Run ». */
  movement: string;
  value: string;
  onChange: (value: string) => void;
  /** What a whole round has: « 400 m », « 10 ». */
  outOf: string;
}

/** What was done of a movement in the last round of an AMRAP, to type: an item of TileRow. */
export function EntryTile({ movement, value, onChange, outOf }: EntryTileProps) {
  const id = useId();
  return (
    <li className="tile tile-input">
      <FigurePictogram movement={movement} />
      <label className="tile-name" htmlFor={id}>
        {movement}
      </label>
      <span className="tile-entry">
        <NumberInput
          id={id}
          value={value}
          onChange={onChange}
          placeholder="0"
          maxLength={5}
          aria-describedby={`${id}-of`}
        />
        <span className="unit" id={`${id}-of`}>
          {trainingTexts("LastRound.Of", outOf)}
        </span>
      </span>
    </li>
  );
}
