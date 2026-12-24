import { Icon } from "./Icon";

export interface RunScaleProps {
  /** « Plus facile », and the movement it gives; null at the end of the ladder. */
  easier: { text: string; movement: string; onChoose: () => void } | null;
  harder: { text: string; movement: string; onChoose: () => void } | null;
}

/** An easier or a harder movement for the set being done. */
export function RunScale({ easier, harder }: RunScaleProps) {
  return (
    <div className="run-scale">
      {easier && (
        <button
          type="button"
          className="btn"
          aria-label={`${easier.text} : ${easier.movement}`}
          onClick={easier.onChoose}
        >
          <span>
            <strong>
              <Icon name="i-down" /> {easier.text}
            </strong>
            <span>{easier.movement}</span>
          </span>
        </button>
      )}
      {harder && (
        <button
          type="button"
          className="btn"
          aria-label={`${harder.text} : ${harder.movement}`}
          onClick={harder.onChoose}
        >
          <span>
            <strong>
              {harder.text} <Icon name="i-up" />
            </strong>
            <span>{harder.movement}</span>
          </span>
        </button>
      )}
    </div>
  );
}
