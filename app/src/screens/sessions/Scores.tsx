import type { ReactNode } from "react";
import { ScoreBand } from "../../components/ScoreBand";
import type { SessionRowScore } from "../../rules/session-rows";

/** The results of a session, on its card and on its page. */
export function Scores({ scores, children }: { scores: readonly SessionRowScore[]; children?: ReactNode }) {
  return (
    <ScoreBand scores={scores.map(({ part, lines }) => ({ part, score: lines.length > 1 ? lines : (lines[0] ?? "") }))}>
      {children}
    </ScoreBand>
  );
}
