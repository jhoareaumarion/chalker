import { componentTexts } from "../texts/texts";
import { FigurePictogram } from "./FigurePictogram";
import { IconButton } from "./IconButton";

export interface MovementRowProps {
  /** Where its reps and its load are changed: an address, or `onOpen` for a page that has none. */
  href?: string;
  onOpen?: () => void;
  /** « Wall ball ». */
  movement: string;
  /** « 15 reps · 9 kg ». */
  summary: string;
  /** Not given for the first one, which cannot go up. */
  onUp?: (() => void) | undefined;
  /** Not given for the last one. */
  onDown?: (() => void) | undefined;
  onRemove: () => void;
  /** The line just added or corrected is tinted. */
  fresh?: boolean;
}

/** A movement of a part that is being corrected: an item of an ordered List. */
export function MovementRow({
  href = "#",
  onOpen,
  movement,
  summary,
  onUp,
  onDown,
  onRemove,
  fresh,
}: MovementRowProps) {
  return (
    <li className="mv-item mv-row" data-new={fresh ? "" : undefined}>
      <a
        className="row mv-head"
        href={href}
        onClick={
          onOpen &&
          ((event) => {
            event.preventDefault();
            onOpen();
          })
        }
      >
        <FigurePictogram movement={movement} />
        <span className="mv-title">
          <span className="row-title">{movement}</span> <span className="mv-sum num">{summary}</span>
        </span>
      </a>
      <div className="mv-acts">
        <IconButton
          look="ghost"
          icon="i-up"
          name={componentTexts("Move.Up.Name", movement)}
          disabled={!onUp}
          onClick={onUp}
        />
        <IconButton
          look="ghost"
          icon="i-down"
          name={componentTexts("Move.Down.Name", movement)}
          disabled={!onDown}
          onClick={onDown}
        />
        <IconButton
          look="ghost-danger"
          icon="i-trash"
          name={componentTexts("Remove.Name", movement)}
          onClick={onRemove}
        />
      </div>
    </li>
  );
}
