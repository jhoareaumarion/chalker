import { useId, useRef, useState } from "react";
import { AmrapResult } from "../../components/AmrapResult";
import { Button } from "../../components/Button";
import { EntryTile } from "../../components/EntryTile";
import { ErrorSummary } from "../../components/ErrorSummary";
import { NumberField } from "../../components/NumberField";
import { PartHeading } from "../../components/PartHeading";
import { SegmentedChoice } from "../../components/SegmentedChoice";
import { TimeField } from "../../components/TimeField";
import { partTextDuration } from "../../rules/part-text";
import { type RunScore, type RunWod, runCountOf, runScoreError } from "../../rules/run-model";
import type { RunPlanPart } from "../../rules/run-plan";
import { runCheckScores, runScoredParts, runScoreExtra, runScoreTime } from "../../rules/run-progress";
import { amrapPartHasBuyIn, amrapPartMaxUnit } from "../../rules/session";
import type { FormError } from "../../rules/session-input";
import { runWords } from "../../run/words";
import { newId } from "../../storage/ids";
import { isCounted, maxScoreError } from "../entry/maxScore";
import { texts as entryTexts } from "../entry/source";
import { RunTitle } from "./RunTitle";
import { Stopped } from "./Stopped";
import type { RunScreenProps } from "./screen";
import { texts } from "./words";

/** « Ton score »: what was done at each WOD, before the summary. */
export function RunScores({ state, press, onQuit }: RunScreenProps) {
  const { plan, progress, stopped } = state;
  // What was wrong at the last « Continuer », as on the site: a message does not come nor go while a number is typed.
  const [refused, setRefused] = useState<{ time: number; errors: ReturnType<typeof runCheckScores> } | null>(null);
  const cards = useRef(new Map<number, HTMLElement>());
  const errors = refused?.errors ?? [];
  const submit = () => {
    const wrong = runCheckScores(plan, progress, newId);
    setRefused(wrong.length > 0 ? { time: (refused?.time ?? 0) + 1, errors: wrong } : null);
    if (wrong.length === 0) press("scored");
  };
  const errorOf = (part: number) => errors.find((error) => error.part === part)?.error ?? null;
  const textOf = (wod: RunWod, error: FormError) => {
    const max = wod.part.type === "amrap" ? amrapPartMaxUnit(wod.part) : null;
    return maxScoreError(
      max,
      progress.scores[wod.part.position]?.extraReps ?? "",
      runScoreError(runWords, error, wod.tiles),
    );
  };
  return (
    <section className="stack">
      <RunTitle onQuit={onQuit}>{runWords.run("Run.Score.Title")}</RunTitle>
      <p className="muted">{texts("Run.Score.Intro")}</p>
      {stopped && <Stopped stopped={stopped} asksScore />}
      {refused && (
        <ErrorSummary
          key={refused.time}
          title={
            errors.length === 1
              ? runWords.run("Run.Score.Missing.One")
              : runWords.run("Run.Score.Missing.Other", String(errors.length))
          }
          errors={errors.flatMap(({ part, error }) => {
            const wod = plan.parts[part]?.wod;
            if (!wod) return [];
            const onSelect = () => cards.current.get(part)?.querySelector<HTMLElement>("[aria-invalid]")?.focus();
            return [{ text: `${wod.scoreTitle} : ${textOf(wod, error)}`, onSelect }];
          })}
        />
      )}
      {runScoredParts(plan, progress).map((i) => {
        const wod = plan.parts[i]?.wod;
        const score = wod && progress.scores[wod.part.position];
        if (!wod || !score) return null;
        const error = errorOf(i);
        return (
          <ScoreCard
            key={wod.part.id}
            onDrawn={(card) => {
              if (card) cards.current.set(i, card);
              else cards.current.delete(i);
            }}
            wod={wod}
            score={score}
            clockSeconds={progress.parts[i]?.steps[0]?.clockSeconds ?? null}
            error={error && { line: error.line, code: error.code, text: textOf(wod, error) }}
            onType={(typed) => press({ score: typed, of: wod.part.position })}
          />
        );
      })}
      <div className="actionbar actionbar-run">
        <Button look="primary" block onClick={submit}>
          {texts("Run.Score.Continue")}
        </Button>
        <Button look="ghost" onClick={() => press("home")}>
          {texts("Run.BackToParts")}
        </Button>
      </div>
    </section>
  );
}

interface ScoreProps {
  wod: NonNullable<RunPlanPart["wod"]>;
  score: RunScore;
  /** When the clock of the WOD was stopped. */
  clockSeconds: number | null;
  error: (Pick<FormError, "line" | "code"> & { text: string }) | null;
  onType: (typed: Partial<RunScore>) => void;
}

function ScoreCard({ onDrawn, ...score }: ScoreProps & { onDrawn: (card: HTMLElement | null) => void }) {
  const id = useId();
  const { part, scoreTitle } = score.wod;
  const Fields = part.type === "for_time" ? TimeScore : part.type === "emom" ? EmomScore : AmrapScore;
  return (
    <section className="card stack-sm" aria-labelledby={id} ref={onDrawn}>
      <PartHeading id={id}>{scoreTitle}</PartHeading>
      <Fields {...score} />
    </section>
  );
}

function AmrapScore({ wod, score, error, onType }: ScoreProps) {
  const id = useId();
  const { part, tiles, setRounds } = wod;
  if (part.type !== "amrap") return null;
  const { rounds, extraReps, lastRoundState, lastRound } = score;
  const max = amrapPartMaxUnit(part);
  if (max) {
    return (
      <NumberField
        label={entryTexts(isCounted(max) ? `Steps.Score.Total.${max}` : "Steps.Score.Total")}
        unit={isCounted(max) ? max : entryTexts("Unit.Reps")}
        maxLength={5}
        hint={amrapPartHasBuyIn(part) && entryTexts("Steps.Score.NoBuyIn")}
        value={extraReps ?? ""}
        onChange={(typed) => onType({ extraReps: typed.trim() })}
        error={error?.text}
      />
    );
  }
  const isTiled = lastRoundState !== null;
  const of = error?.line != null ? "tile" : error?.code === "extraRepsInvalid" && !isTiled ? "extra" : "rounds";
  return (
    <AmrapResult
      rounds={rounds ?? ""}
      onRounds={setRounds === null ? (typed) => onType({ rounds: typed.trim() }) : null}
      error={error && { id: `${id}-error`, text: error.text, of }}
      {...(isTiled
        ? {
            extra: String(runScoreExtra(score, wod)),
            lastRound: lastRoundState,
            onLastRound: (state) => onType({ lastRoundState: state }),
          }
        : { extra: extraReps ?? "", onExtra: (typed) => onType({ extraReps: typed.trim() }) })}
    >
      {tiles.map(
        (tile, i) =>
          tile.count > 0 && (
            <EntryTile
              // biome-ignore lint/suspicious/noArrayIndexKey: a movement may be there twice.
              key={i}
              movement={tile.name}
              outOf={runCountOf(tile)}
              value={lastRound[i] ?? ""}
              onChange={(typed) =>
                onType({ lastRound: tiles.map((_, l) => (l === i ? typed.trim() : (lastRound[l] ?? null))) })
              }
              errorId={error?.line === i ? `${id}-error` : undefined}
            />
          ),
      )}
    </AmrapResult>
  );
}

function EmomScore({ wod, score, error, onType }: ScoreProps) {
  return (
    <NumberField
      label={texts("Run.Score.Result")}
      unit={entryTexts("Unit.Reps")}
      maxLength={5}
      hint={wod.sum > 0 && texts("Run.Score.SumHint")}
      value={score.totalReps ?? ""}
      onChange={(typed) => onType({ totalReps: typed.trim() })}
      error={error?.text}
    />
  );
}

function TimeScore({ wod, score, clockSeconds, error, onType }: ScoreProps) {
  const { timeMinutes, timeSeconds, outcome, repsMissing } = score;
  // As it is typed: 1:75 is 2:15 only once the field is left.
  const [time, setTime] = useState(() =>
    timeMinutes || timeSeconds ? partTextDuration(Number(timeMinutes) * 60 + Number(timeSeconds)) : "",
  );
  const hasCap = wod.part.type === "for_time" && wod.part.timeCapSeconds !== null;
  return (
    <>
      {hasCap && (
        <SegmentedChoice
          label={entryTexts("Field.Outcome")}
          options={[
            { value: "finished", text: entryTexts("Outcome.Finished") },
            { value: "capped", text: entryTexts("Outcome.Capped") },
          ]}
          value={outcome}
          onChange={(chosen) => onType({ outcome: chosen })}
        />
      )}
      {outcome === "capped" ? (
        <NumberField
          label={entryTexts("Field.RepsMissing")}
          unit={entryTexts("Unit.Reps")}
          maxLength={5}
          hint={entryTexts("Field.RepsMissing.Hint")}
          value={repsMissing ?? ""}
          onChange={(typed) => onType({ repsMissing: typed.trim() })}
          error={error?.text}
        />
      ) : (
        <TimeField
          label={entryTexts("Field.Time")}
          hint={
            clockSeconds
              ? texts("Run.Score.Stopped", partTextDuration(clockSeconds))
              : entryTexts("Steps.Score.Time.Hint")
          }
          value={time}
          onChange={(typed) => {
            setTime(typed);
            onType(runScoreTime(typed));
          }}
          error={error?.text}
        />
      )}
    </>
  );
}
