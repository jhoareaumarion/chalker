import { useState } from "react";
import { movementPickerTexts as texts } from "../texts/texts";
import { Button } from "./Button";
import { Check } from "./Check";
import { MovementSearch, type MovementSearchProps } from "./MovementSearch";

export interface MovementPickerProps extends MovementSearchProps {
  /** The ids of the movements the part already has: they say so, and can be added again. */
  listed: ReadonlySet<string>;
  /** The part takes no more movement. */
  full?: boolean;
  /** The ids of the movements ticked, in the order they were ticked. */
  onAdd: (ids: string[]) => void;
}

/** Adds movements to a part: the catalogue, filtered while the athlete types. To change one, MovementReplacer. */
export function MovementPicker({ listed, full, onAdd, ...search }: MovementPickerProps) {
  const [ticked, setTicked] = useState<string[]>([]);
  return (
    <MovementSearch
      {...search}
      title={texts("Title")}
      closeName={texts("Close")}
      hint={texts("Again")}
      choice={({ id, name }) => (
        <Check
          checked={ticked.includes(id)}
          onChange={(checked) => setTicked(checked ? [...ticked, id] : ticked.filter((other) => other !== id))}
        >
          {name}
          {listed.has(id) && <span className="muted small"> {texts("Listed")}</span>}
        </Check>
      )}
    >
      {(hidden) => {
        const away = search.groups
          .flatMap(({ movements }) => movements)
          .filter((movement) => ticked.includes(movement.id) && hidden(movement))
          .map(({ name }) => name);
        return (
          <>
            <Button
              block
              icon="i-plus"
              disabled={full || ticked.length === 0}
              onClick={() => {
                onAdd(ticked);
                setTicked([]);
              }}
            >
              {ticked.length > 0 ? texts("AddSelection.Count", String(ticked.length)) : texts("AddSelection")}
            </Button>
            {away.length > 0 && (
              <p className="hint">
                {away.length === 1
                  ? texts("Hidden.One", away.join())
                  : texts("Hidden.Other", String(away.length), away.join(", "))}
              </p>
            )}
          </>
        );
      }}
    </MovementSearch>
  );
}
