import { useId } from "react";
import { Computed } from "../../../components/Computed";
import { EntryTile } from "../../../components/EntryTile";
import { ErrorMessage } from "../../../components/ErrorMessage";
import { NumberField } from "../../../components/NumberField";
import { SegmentedChoice } from "../../../components/SegmentedChoice";
import { Stepper } from "../../../components/Stepper";
import { TileRow } from "../../../components/TileRow";
import { TimeField } from "../../../components/TimeField";
import type { StepsPart, StepsScore } from "../../../rules/session-steps";
import { stepsWithPart } from "../../../rules/steps-flow";
import {
  stepsCountsOf,
  stepsIsCapped,
  stepsLineUnit,
  stepsMadeRounds,
  stepsMaxUnit,
  stepsRoundsGiven,
  stepsUnitOf,
} from "../../../rules/steps-rules";
import { stepsScoreSaid, stepsTitleOf } from "../../../rules/steps-text";
import { isCounted, maxScoreError } from "../maxScore";
import { texts, words } from "../source";
import { errorOf, useStep } from "../step";

interface ScoreProps {
  part: StepsPart;
  p: number;
  set: (score: Partial<StepsScore>) => void;
}

/** The score of one part; with several parts, a card that names its own. */
export function ScoreFields({ p }: { p: number }) {
  const { entry, change } = useStep();
  const id = useId();
  const part = entry.parts[p];
  if (!part) return null;
  const several = entry.parts.length > 1;
  const Fields = part.type === "for_time" ? TimeScore : part.type === "emom" ? EmomScore : AmrapScore;
  return (
    <section className={several ? "stack card" : "stack"} aria-labelledby={id}>
      <h2 id={id}>{several ? stepsTitleOf(part, words) : texts("Steps.Score.Title")}</h2>
      <Fields
        part={part}
        p={p}
        set={(score) =>
          change((now) => stepsWithPart(now, p, (each) => ({ ...each, score: { ...each.score, ...score } })))
        }
      />
    </section>
  );
}

function AmrapScore({ part, p, set }: ScoreProps) {
  const step = useStep();
  const { change } = step;
  const { score } = part;
  // The rounds follow the sets, when a movement says each of them.
  const made = stepsMadeRounds(part) !== null;
  const unit = stepsUnitOf(part);
  const max = stepsMaxUnit(part);
  const totalError = errorOf(step, `score-total-${p}`);
  const counts = stepsCountsOf(part);
  const round = counts.reduce((sum, count) => sum + count, 0);
  const tilesError = errorOf(step, `score-tiles-${p}`);
  const tilesErrorId = `entry-tiles-error-${p}`;
  return (
    <>
      {!max && !made && (
        <SegmentedChoice
          label={texts("Steps.Figures.CountIn")}
          options={[
            { value: "rounds", text: texts("Steps.Score.Rounds") },
            { value: "reps", text: texts("Steps.Score.Reps") },
          ]}
          value={unit}
          onChange={(chosen) => set({ unit: chosen })}
        />
      )}
      {unit === "reps" ? (
        <NumberField
          label={texts(isCounted(max) ? `Steps.Score.Total.${max}` : "Steps.Score.Total")}
          unit={isCounted(max) ? max : texts("Unit.Reps")}
          maxLength={5}
          hint={part.withBuyIn && part.buyIn.length > 0 && texts("Steps.Score.NoBuyIn")}
          value={score.total}
          onChange={(total) => set({ total: total.trim() })}
          error={totalError && maxScoreError(max, score.total, totalError)}
        />
      ) : (
        <div className="stack">
          <Stepper
            label={texts("Field.Rounds")}
            less={texts("Steps.Score.Rounds.Less")}
            more={texts("Steps.Score.Rounds.More")}
            min={0}
            max={999}
            value={stepsRoundsGiven(part)}
            onChange={(rounds) => !made && set({ rounds: rounds.trim() })}
            error={errorOf(step, `score-rounds-${p}`)}
          />
          <SegmentedChoice
            label={texts("LastRound.Partial")}
            options={[
              { value: "detail", text: texts("Steps.Score.Detail") },
              { value: "total", text: texts("LastRound.Total") },
            ]}
            value={score.last}
            onChange={(last) => set({ last })}
          />
          {score.last === "detail" ? (
            <div className="stack-sm">
              <TileRow>
                {part.lines.map((line, i) => {
                  const count = counts[i] ?? 0;
                  // A rest, or a movement that counts nothing.
                  if (count === 0) return null;
                  const counted = stepsLineUnit(line);
                  return (
                    <EntryTile
                      // biome-ignore lint/suspicious/noArrayIndexKey: a movement may be there twice.
                      key={i}
                      movement={line.name}
                      outOf={counted === "reps" ? String(count) : `${count} ${counted}`}
                      value={line.done}
                      onChange={(done) =>
                        change((now) =>
                          stepsWithPart(now, p, (each) => ({
                            ...each,
                            lines: each.lines.map((one, l) => (l === i ? { ...one, done: done.trim() } : one)),
                          })),
                        )
                      }
                      errorId={tilesError && step.error?.line === i ? tilesErrorId : undefined}
                    />
                  );
                })}
              </TileRow>
              {tilesError && <ErrorMessage id={tilesErrorId}>{tilesError}</ErrorMessage>}
            </div>
          ) : (
            <Stepper
              label={texts("Steps.Score.Extra")}
              less={texts("Steps.Score.Extra.Less")}
              more={texts("Steps.Score.Extra.More")}
              min={0}
              // A part in words alone has no round to measure the last one by.
              max={round > 0 ? round - 1 : 999}
              unit={texts("Unit.Reps")}
              hint={round > 0 && texts("Steps.Score.Extra.Hint", String(round))}
              value={score.extra}
              onChange={(extra) => set({ extra: extra.trim() })}
              error={errorOf(step, `score-extra-${p}`)}
            />
          )}
          <Computed label={texts("Steps.Score.Output")}>{stepsScoreSaid(part, words)}</Computed>
        </div>
      )}
    </>
  );
}

function EmomScore({ part, p, set }: ScoreProps) {
  const step = useStep();
  const inCalories = part.lines.every((line) => line.countedIn === "cal");
  return (
    <NumberField
      label={texts("Steps.Score.Emom")}
      unit={inCalories ? "cal" : texts("Unit.Reps")}
      maxLength={5}
      hint={texts("Steps.Score.Emom.Hint")}
      value={part.score.total}
      onChange={(total) => set({ total: total.trim() })}
      error={errorOf(step, `score-total-${p}`)}
    />
  );
}

function TimeScore({ part, p, set }: ScoreProps) {
  const step = useStep();
  const { score } = part;
  const capped = stepsIsCapped(part);
  return (
    <>
      {part.withCap && (
        <SegmentedChoice
          label={texts("Field.Outcome")}
          options={[
            { value: "finished", text: texts("Outcome.Finished") },
            { value: "capped", text: texts("Outcome.Capped") },
          ]}
          value={capped ? "capped" : "finished"}
          onChange={(outcome) => set({ outcome })}
        />
      )}
      {capped ? (
        <div className="stack">
          <Stepper
            label={texts("Field.RepsMissing")}
            less={texts("Steps.Score.Extra.Less")}
            more={texts("Steps.Score.Extra.More")}
            min={1}
            max={999}
            unit={texts("Unit.Reps")}
            hint={texts("Field.RepsMissing.Hint")}
            value={score.missing}
            onChange={(missing) => set({ missing: missing.trim() })}
            error={errorOf(step, `score-missing-${p}`)}
          />
          <Computed label={texts("Steps.Score.Output")}>{stepsScoreSaid(part, words)}</Computed>
        </div>
      ) : (
        <TimeField
          label={texts("Field.Time")}
          hint={texts("Steps.Score.Time.Hint")}
          value={score.time}
          onChange={(time) => set({ time })}
          error={errorOf(step, `score-time-${p}`)}
        />
      )}
    </>
  );
}
