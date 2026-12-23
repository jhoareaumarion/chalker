import { type ReactNode, useId } from "react";

export interface LevelSliderProps {
  /** « Ma meilleure série ». */
  label: ReactNode;
  /** The levels from « 0 »: `mark` under the track, `words` for the level chosen, « En progrès · 5 reps ». */
  levels: readonly { mark: string; words: string }[];
  /** The place of the level in `levels`. */
  value: number;
  onChange: (value: number) => void;
}

/** The level reached on a skill: a slider that stops on the levels only. */
export function LevelSlider({ label, levels, value, onChange }: LevelSliderProps) {
  const id = useId();
  const words = levels[value]?.words;
  return (
    <>
      <label className="eyebrow" htmlFor={id}>
        {label}
      </label>
      <output className="score score-md lv-out" htmlFor={id}>
        {words}
      </output>
      <div className="lv">
        <input
          className="lv-range"
          type="range"
          id={id}
          min={0}
          max={levels.length - 1}
          step={1}
          value={value}
          onChange={(event) => onChange(Number(event.target.value))}
          aria-valuetext={words}
        />
        <div className="lv-scale" aria-hidden="true">
          {levels.map(({ mark }) => (
            <span key={mark}>{mark}</span>
          ))}
        </div>
      </div>
    </>
  );
}
