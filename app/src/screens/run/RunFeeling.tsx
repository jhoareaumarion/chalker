import { Button } from "../../components/Button";
import { FeelField } from "../../components/FeelField";
import type { Feeling } from "../../storage/tables";
import { RunTitle } from "./RunTitle";
import { texts } from "./words";

export interface RunFeelingProps {
  /** What is answered so far; null when nothing is. */
  feeling: Feeling | null;
  onAnswer: (answers: Pick<Feeling, "fatigue" | "soreness">) => void;
  onDone: () => void;
  onBack: () => void;
  /** Where the way back leads, when it does not leave the run. */
  backName?: string | undefined;
}

/** « Ton ressenti »: fatigue and soreness, before anything of the nights is shown (ADR 0070 section 3). */
export function RunFeeling({ feeling, onAnswer, onDone, onBack, backName }: RunFeelingProps) {
  const fatigue = feeling?.fatigue ?? null;
  const soreness = feeling?.soreness ?? null;
  const isAnswered = fatigue !== null || soreness !== null;
  return (
    <section className="stack">
      <RunTitle onQuit={onBack} name={backName}>
        {texts("Feel.Title")}
      </RunTitle>
      <p className="muted">{texts("Feel.Intro")}</p>
      <FeelField scale="fatigue" value={fatigue} onChange={(value) => onAnswer({ fatigue: value, soreness })} />
      <FeelField scale="soreness" value={soreness} onChange={(value) => onAnswer({ fatigue, soreness: value })} />
      <div className="actionbar actionbar-run">
        <Button look={isAnswered ? "primary" : undefined} block onClick={onDone}>
          {texts(isAnswered ? "Feel.Continue" : "Feel.Skip")}
        </Button>
      </div>
    </section>
  );
}
