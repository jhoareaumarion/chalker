import { classes } from "./classes";

export interface RoundBubble {
  isCurrent: boolean;
  /** Its sets, in the colour of the skillset each one works. */
  sets: readonly { skillset: string | null; isDone: boolean }[];
}

/** The rounds of a part, a disc each with a slice for each set, filled once done. `name`: « Tour 2 sur 3 ». */
export function RoundBubbles({ name, rounds }: { name: string; rounds: readonly RoundBubble[] }) {
  return (
    <div className="run-rounds" role="img" aria-label={name}>
      {rounds.map(({ isCurrent, sets }, round) => (
        <svg
          // biome-ignore lint/suspicious/noArrayIndexKey: a round is its place.
          key={round}
          viewBox="0 0 40 40"
          className={classes("run-bubble", isCurrent && "is-current")}
          aria-hidden="true"
        >
          {sets.map(({ skillset, isDone }, n) => (
            // biome-ignore lint/suspicious/noArrayIndexKey: a set is its place.
            <g key={n} className={classes(skillset && `family-${skillset}`, isDone && "is-done") || undefined}>
              <Slice at={n} of={sets.length} />
            </g>
          ))}
        </svg>
      ))}
    </div>
  );
}

function Slice({ at, of }: { at: number; of: number }) {
  if (of === 1) {
    return (
      <>
        <circle className="run-fill" cx="20" cy="20" r="17" />
        <circle className="run-ring" cx="20" cy="20" r="17" />
      </>
    );
  }
  // The first slice starts at the bottom left, so that two are split on the diagonal.
  const point = (turn: number) => {
    const angle = turn * 2 * Math.PI;
    return `${(20 + 17 * Math.sin(angle)).toFixed(2)} ${(20 - 17 * Math.cos(angle)).toFixed(2)}`;
  };
  const from = 0.625 + at / of;
  const arc = `${point(from)} A17 17 0 0 1 ${point(from + 1 / of)}`;
  return (
    <>
      <path className="run-fill" d={`M20 20 L${arc} Z`} />
      <path className="run-ring" d={`M${arc}`} />
    </>
  );
}
