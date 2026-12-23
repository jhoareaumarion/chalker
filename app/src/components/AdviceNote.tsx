import { classes } from "./classes";
import { Icon } from "./Icon";

export interface AdviceNoteProps {
  /** « Encore 6 nuits avant tes valeurs habituelles. ». */
  children: string;
  source?: string;
  /** In place of SessionAdvice, while there are not enough nights; else at its end. */
  alone?: boolean;
}

/** How the advice is made, or what it waits for. */
export function AdviceNote({ children, source, alone }: AdviceNoteProps) {
  return (
    <p className={classes(alone && "card", "prep-few", !alone && "muted small")}>
      <Icon name="i-info" />
      <span>
        {children}
        {source && <span className="muted small data-source">{source}</span>}
      </span>
    </p>
  );
}
