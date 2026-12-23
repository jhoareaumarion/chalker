import { useId } from "react";
import { classes } from "./classes";
import { ErrorMessage } from "./ErrorMessage";
import { described } from "./Field";
import { LiftPictogram } from "./LiftPictogram";
import { NumberInput } from "./NumberInput";

export interface LoadTileProps {
  /** « Back squat ». */
  lift: string;
  /** As it is typed: « 102,5 ». */
  value: string;
  onChange: (value: string) => void;
  unit: string;
  error?: string;
}

/** A lift and the load of its 1RM, to type: an item of Picks. */
export function LoadTile({ lift, value, onChange, unit, error }: LoadTileProps) {
  const id = useId();
  return (
    <li>
      <div className={classes("card level-tile", error && "is-invalid")}>
        <LiftPictogram lift={lift} />
        <label className="level-tile-name" htmlFor={id}>
          {lift}
        </label>
        <div className="with-unit">
          <NumberInput
            id={id}
            {...described(id, undefined, error)}
            value={value}
            onChange={onChange}
            decimal
            width={6}
            maxLength={6}
          />
          <span className="unit">{unit}</span>
        </div>
        {error && <ErrorMessage id={`${id}-error`}>{error}</ErrorMessage>}
      </div>
    </li>
  );
}
