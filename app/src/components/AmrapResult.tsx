import type { ReactNode } from "react";
import { trainingTexts } from "../texts/texts";
import { ErrorMessage } from "./ErrorMessage";
import { NumberInput } from "./NumberInput";
import { Segments } from "./Segments";
import { TileRow } from "./TileRow";

export type LastRound = "partial" | "full";

export interface AmrapResultProps {
  /** The complete rounds, as typed. */
  rounds: string;
  /** Null when the rounds follow from the sets of the movements. */
  onRounds: ((rounds: string) => void) | null;
  /** The reps after them: the screen adds up the tiles, and gives 0 when the last round is complete. */
  extra: string;
  /** For a round that counts nothing, a WOD in words: the reps are typed, and there is no last round to tell. */
  onExtra?: (extra: string) => void;
  lastRound?: LastRound;
  onLastRound?: (lastRound: LastRound) => void;
  /** An EntryTile for each movement; not shown when the last round is complete. */
  children?: ReactNode;
  /** Why it was refused, and the number to correct; a tile says it itself, with the `id` given here. */
  error?: { id: string; text: string; of: "rounds" | "extra" | "tile" } | null;
}

/** The result of an AMRAP: its rounds, and what was done of the last one. */
export function AmrapResult(props: AmrapResultProps) {
  const { rounds, onRounds, extra, onExtra, lastRound = "partial", onLastRound, children, error } = props;
  const refused = (of: "rounds" | "extra") =>
    error?.of === of && ({ "aria-invalid": true, "aria-describedby": error.id } as const);
  return (
    <fieldset className="field stack-sm">
      <legend className="label">{trainingTexts("Result")}</legend>
      <div className="score-line">
        {onRounds ? (
          <NumberInput
            value={rounds}
            onChange={onRounds}
            width={4}
            maxLength={5}
            aria-label={trainingTexts("Rounds")}
            {...refused("rounds")}
          />
        ) : (
          <output className="score-extra num" aria-label={trainingTexts("Rounds")}>
            {rounds}
          </output>
        )}
        <span className="unit" aria-hidden="true">
          {trainingTexts("Unit.Rounds")}
        </span>
        <span className="duration-sep" aria-hidden="true">
          {"+"}
        </span>
        {onExtra ? (
          <NumberInput
            value={extra}
            onChange={onExtra}
            width={4}
            maxLength={5}
            aria-label={trainingTexts("ExtraReps")}
            {...refused("extra")}
          />
        ) : (
          <output className="score-extra num" aria-label={trainingTexts("ExtraReps")}>
            {extra}
          </output>
        )}
        <span className="unit">{trainingTexts("Unit.Reps")}</span>
      </div>
      {onLastRound && (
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
      )}
      {error && <ErrorMessage id={error.id}>{error.text}</ErrorMessage>}
    </fieldset>
  );
}
