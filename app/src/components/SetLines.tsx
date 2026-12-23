import type { ReactNode } from "react";
import { EffortPill, type EffortPillProps } from "./EffortPill";

export interface SetLine {
  id: string;
  /** « 1 × 5 @ 100 kg », and the tag « PR » or « Échec ». */
  text: ReactNode;
  effort?: EffortPillProps;
}

/** The sets of a lift, one per line. */
export function SetLines({ sets }: { sets: readonly SetLine[] }) {
  return (
    <ol className="sets-view">
      {sets.map(({ id, text, effort }) =>
        effort ? (
          <li key={id} className="set-row">
            <span>{text}</span>
            <EffortPill {...effort} />
          </li>
        ) : (
          <li key={id}>{text}</li>
        ),
      )}
    </ol>
  );
}
