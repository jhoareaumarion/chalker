import { trainingTexts } from "../texts/texts";
import { Icon } from "./Icon";

/** Against the maximum predicted for that many reps: some left, close to it, or above it. */
export type Effort = "reserve" | "near" | "beyond";

export interface EffortPillProps {
  effort: Effort;
  /** Of the 1RM, whole: 86. */
  percent: number;
  /** For a screen reader, when it is not the percentage of a 1RM: « 86 % du 1RM estimé, de la marge ». */
  name?: string;
}

const icons = { reserve: "i-check", near: "i-warn", beyond: "i-up" } as const;

/** How heavy a set is, at the end of its line. A lift without a 1RM has none. */
export function EffortPill({ effort, percent, name }: EffortPillProps) {
  const label = (
    <>
      <Icon name={icons[effort]} />
      {trainingTexts("Effort.Percent", String(percent))}
    </>
  );
  return (
    <span
      className={`effort effort-${effort}`}
      data-fill={Math.min(100, Math.round(percent / 5) * 5)}
      role="img"
      aria-label={name ?? trainingTexts("Effort.Name", String(percent), trainingTexts(`Effort.${effort}`))}
    >
      <span className="effort-label">{label}</span>
      {/* The same words in the colour that goes on the fill. */}
      <span className="effort-label effort-over" aria-hidden="true">
        {label}
      </span>
    </span>
  );
}
