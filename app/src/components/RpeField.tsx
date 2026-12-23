import { useId } from "react";
import { trainingTexts } from "../texts/texts";
import { classes } from "./classes";
import { type Rpe, rpeWords } from "./RpeChip";

export interface RpeFieldProps {
  value: Rpe | null;
  /** Null when the athlete takes the note back. */
  onChange: (value: Rpe | null) => void;
  /** « Effacer la note », when one is saved. */
  clearable?: boolean;
  /** Adds « (facultatif) » after the question. */
  optional?: boolean;
  /** The page already asks the question: it is only read by a screen reader. */
  titled?: boolean;
}

const levels: readonly Rpe[] = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

/** The effort of a session: ten numbers, what the chosen one means, and the whole scale folded. */
export function RpeField({ value, onChange, clearable, optional, titled }: RpeFieldProps) {
  const id = useId();
  const words = (rpe: Rpe) => (
    <>
      <strong>{rpeWords(rpe)}</strong>
      {" : "}
      {trainingTexts(`Rpe.Why.${rpe}`)}
    </>
  );
  return (
    <fieldset className="rpe stack-sm">
      <legend className={classes(titled && "visually-hidden") || undefined}>
        {trainingTexts("Rpe.Question")}
        {optional && (
          <>
            {" "}
            <span className="optional">{trainingTexts("Rpe.Optional")}</span>
          </>
        )}
      </legend>
      <div className="rpe-grid">
        {levels.map((rpe) => (
          <div key={rpe} className="rpe-item">
            <input
              type="radio"
              id={`${id}-${rpe}`}
              name={id}
              value={rpe}
              checked={rpe === value}
              onChange={() => onChange(rpe)}
            />
            <label htmlFor={`${id}-${rpe}`} className={`rpe-${rpe} num`}>
              {rpe}
            </label>
          </div>
        ))}
      </div>
      <div aria-live="polite">
        <p className="rpe-hint hint">{trainingTexts("Rpe.Hint")}</p>
        {/* All there: the stylesheet shows the one of the chosen number. */}
        {levels.map((rpe) => (
          <p key={rpe} className={`rpe-say rpe-say-${rpe}`}>
            <strong>
              {rpe}
              {" · "}
              {rpeWords(rpe)}
            </strong>
            {" : "}
            {trainingTexts(`Rpe.Why.${rpe}`)}
          </p>
        ))}
      </div>
      {clearable && (
        <div className="rpe-clear">
          <label className="check">
            <input type="radio" name={id} value="" checked={value === null} onChange={() => onChange(null)} />{" "}
            <span>{trainingTexts("Rpe.Clear")}</span>
          </label>
        </div>
      )}
      <details className="rpe-scale">
        <summary>{trainingTexts("Rpe.Scale")}</summary>
        <ul className="stack-sm">
          {levels.map((rpe) => (
            <li key={rpe}>
              <span className={`rpe-chip rpe-${rpe} num`}>{rpe}</span>
              <span>{words(rpe)}</span>
            </li>
          ))}
        </ul>
      </details>
    </fieldset>
  );
}
