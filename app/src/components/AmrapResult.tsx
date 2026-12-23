import type { ReactNode } from "react";
import { trainingTexts } from "../texts/texts";
import { NumberInput } from "./NumberInput";
import { Segments } from "./Segments";
import { TileRow } from "./TileRow";

export type LastRound = "partial" | "full";

export interface AmrapResultProps {
  /** The complete rounds, as typed. */
  rounds: string;
  onRounds: (rounds: string) => void;
  /** The reps after them: the screen adds up the tiles, and gives 0 when the last round is complete. */
  extra: string;
  lastRound: LastRound;
  onLastRound: (lastRound: LastRound) => void;
  /** An EntryTile for each movement; not shown when the last round is complete. */
  children: ReactNode;
}

/** The result of an AMRAP: its rounds, and what was done of the last one. */
export function AmrapResult({ rounds, onRounds, extra, lastRound, onLastRound, children }: AmrapResultProps) {
  return (
    <fieldset className="field stack-sm">
      <legend className="label">{trainingTexts("Result")}</legend>
      <div className="score-line">
        <NumberInput value={rounds} onChange={onRounds} width={4} maxLength={5} aria-label={trainingTexts("Rounds")} />
        <span className="unit" aria-hidden="true">
          {trainingTexts("Unit.Rounds")}
        </span>
        <span className="duration-sep" aria-hidden="true">
          {"+"}
        </span>
        <output className="score-extra num" aria-label={trainingTexts("ExtraReps")}>
          {extra}
        </output>
        <span className="unit">{trainingTexts("Unit.Reps")}</span>
      </div>
      <div className="last-round stack-sm">
        <Segments<LastRound>
          look="round"
          name={trainingTexts("LastRound")}
          options={[
            { value: "partial", text: trainingTexts("LastRound.Partial") },
            { value: "full", text: trainingTexts("LastRound.Full") },
          ]}
          value={lastRound}
          onChange={onLastRound}
        />
        <TileRow>{children}</TileRow>
      </div>
    </fieldset>
  );
}
