import { movementPickerTexts as texts } from "../texts/texts";
import { Button } from "./Button";
import { type Movement, MovementSearch, type MovementSearchProps } from "./MovementSearch";

export interface MovementReplacerProps extends MovementSearchProps {
  /** The movement to change. */
  replaced: Movement;
  onReplace: (id: string) => void;
}

/** Puts another movement in the place of one: a tap chooses it. */
export function MovementReplacer({ replaced, onReplace, ...search }: MovementReplacerProps) {
  return (
    <MovementSearch
      {...search}
      title={texts("Replace.Title", replaced.name)}
      closeName={texts("Replace.Close")}
      hint={texts("Replace.Hint")}
      choice={({ id, name }) => (
        <Button look="ghost" block disabled={id === replaced.id} onClick={() => onReplace(id)}>
          {name}
          {id === replaced.id && <span className="muted small"> {texts("Current")}</span>}
        </Button>
      )}
    />
  );
}
