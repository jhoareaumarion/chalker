import type { ReactNode } from "react";
import { classes } from "./classes";
import { Icon } from "./Icon";
import { type Skillset, skillsetClass } from "./skillset";

export interface PickProps {
  /** « Tirage ». */
  name: string;
  /** Its pictogram. */
  picture?: ReactNode;
  /** Its Gauge, under its name. */
  gauge?: ReactNode;
  /** « 5 × 5 ». */
  count?: string;
  /** « 5 sur 12 acquis ». */
  note?: ReactNode;
  /** A lift worth testing again: « 1RM · 5 mois », and the same in words for a screen reader. */
  mark?: { short: string; name: string } | undefined;
  /** What choosing it with the others causes: « Gêne Deadlift ». */
  warning?: string;
  /** Gives it the colour of its skillset. */
  skillset?: Skillset;
  /** An achieved skill, quieter. */
  achieved?: boolean;
  checked: boolean;
  onChange: (checked: boolean) => void;
  disabled?: boolean;
  /** The name of the group, when only one can be chosen. */
  oneOf?: string;
}

/** A box to tick drawn as a tile: an item of Picks. */
export function Pick(props: PickProps) {
  const { name, picture, gauge, count, note, mark, warning, skillset, achieved, checked, onChange, disabled, oneOf } =
    props;
  return (
    <li className={classes(skillsetClass(skillset), achieved && "is-achieved") || undefined}>
      <label className="pick">
        <input
          type={oneOf ? "radio" : "checkbox"}
          name={oneOf}
          checked={checked}
          onChange={(event) => onChange(event.target.checked)}
          disabled={disabled}
        />
        <span className="pick-mark" aria-hidden="true">
          <Icon name="i-check" />
        </span>
        {picture}
        <span className="pick-name">{name}</span>
        {gauge}
        {count && <span className="count">{count}</span>}
        {note && <span className="pick-note num">{note}</span>}
        {mark && (
          <span data-retest="">
            <Icon name="i-target" />
            <span>
              <span className="visually-hidden">{mark.name} </span>
              <span aria-hidden="true">{mark.short}</span>
            </span>
          </span>
        )}
        {warning && (
          <span className="pick-warn">
            <Icon name="i-warn" />
            <span>{warning}</span>
          </span>
        )}
      </label>
    </li>
  );
}
