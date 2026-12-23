import type { ReactNode } from "react";
import { Icon } from "./Icon";

export interface ChoiceGroupProps {
  name: string;
  /** How many it holds, or how many match a search. */
  count: number;
  open: boolean;
  onToggle: (open: boolean) => void;
  /** <li> elements. */
  children: ReactNode;
}

/** A part of a long list, folded under its name. Several go in a <div className="choice-groups">. */
export function ChoiceGroup({ name, count, open, onToggle, children }: ChoiceGroupProps) {
  return (
    <details
      className="choice-group"
      open={open}
      onToggle={(event) => {
        if (event.currentTarget.open !== open) onToggle(event.currentTarget.open);
      }}
    >
      <summary>
        <Icon name="i-chevron" className="choice-group-chev" /> {name}{" "}
        <span className="choice-group-count">{count}</span>
      </summary>
      <ul>{children}</ul>
    </details>
  );
}
