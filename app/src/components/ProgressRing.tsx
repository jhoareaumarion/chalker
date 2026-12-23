import { skillTexts } from "../texts/texts";

export interface ProgressRingProps {
  achieved: number;
  /** Skills begun and not achieved. */
  started?: number;
  total: number;
}

/** How much of a skillset is achieved, in its colour: « 9/12 ». */
export function ProgressRing({ achieved, started = 0, total }: ProgressRingProps) {
  const arc = (count: number) => `${Math.floor((count * 100) / total)} 100`;
  return (
    <span className="ring">
      <svg viewBox="0 0 44 44" aria-hidden="true" focusable="false">
        <circle className="ring-track" cx="22" cy="22" r="19" />
        {started > 0 && (
          <circle
            className="ring-started"
            cx="22"
            cy="22"
            r="19"
            pathLength="100"
            strokeDasharray={arc(achieved + started)}
          />
        )}
        <circle className="ring-value" cx="22" cy="22" r="19" pathLength="100" strokeDasharray={arc(achieved)} />
      </svg>
      <span className="ring-count">
        {`${achieved}/${total}`}
        <span className="visually-hidden">
          {" "}
          {skillTexts("Achieved")}
          {started > 0 && `, ${skillTexts("Started", String(started))}`}
        </span>
      </span>
    </span>
  );
}
