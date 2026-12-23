import type { ReactNode } from "react";

export interface PartScore {
  /** « AMRAP 8′ », shown when the session has several scores. */
  part: string;
  /** « 7t + 3 »; for a Force part, one line per lift. */
  score: string | readonly string[];
}

export interface ScoreBandProps {
  scores?: readonly PartScore[];
  /** What the session asks for, or its effort: RpeChip, RateChip or RunChip. */
  children?: ReactNode;
}

/** The result of a session, between its title and its parts. */
export function ScoreBand({ scores = [], children }: ScoreBandProps) {
  return (
    <div className="score-band">
      {scores.length > 0 && (
        <p className="score-hero">
          {scores.map(({ part, score }, at) => (
            // biome-ignore lint/suspicious/noArrayIndexKey: two parts may have the same name.
            <span key={at} className="score-hero-item">
              {scores.length > 1 && (
                <>
                  <span className="score-kind">{part}</span>{" "}
                </>
              )}
              <span className="num">
                {typeof score === "string" ? (
                  score
                ) : (
                  <span className="score-lines">
                    {score.map((line) => (
                      <span key={line}>{line}</span>
                    ))}
                  </span>
                )}
              </span>
            </span>
          ))}
        </p>
      )}
      {children}
    </div>
  );
}
