import { Fragment, useId } from "react";
import { timeZone } from "../../clock";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { Check } from "../../components/Check";
import { FigurePictogram } from "../../components/FigurePictogram";
import { PartHeading } from "../../components/PartHeading";
import type { Rpe } from "../../components/RpeChip";
import { RpeField } from "../../components/RpeField";
import { RunPartRow } from "../../components/RunPartRow";
import { TileRow } from "../../components/TileRow";
import { runMinutes, runScoredParts } from "../../rules/run-progress";
import { type RecapTag, type RecapTile, runFailedSets, runFound, runRecap } from "../../rules/run-recap";
import { runPartStatus } from "../../rules/run-screen";
import { watchSource } from "../../rules/watch-texts";
import type { Workout } from "../../rules/workout";
import { workoutViewOf } from "../../rules/workout-view";
import type { RunSaved } from "../../run/openRun";
import { runWords } from "../../run/words";
import { newId } from "../../storage/ids";
import { common } from "../../texts/texts";
import { DurationCardView } from "../correct/DurationCardView";
import { RunTitle } from "./RunTitle";
import { type RunScreenProps, useTime } from "./screen";
import { sportName, texts } from "./words";

export type RunRefusal = Exclude<RunSaved["problem"], null> | "failed";

export interface RunRecapProps extends RunScreenProps {
  /** The workout of the watch that goes with the run, when the phone has it. */
  workout: Workout | null;
  linked: boolean;
  onLinked: (linked: boolean) => void;
  /** Why it is not saved yet. */
  refusal: RunRefusal | null;
  saving: boolean;
  onSave: () => void;
}

/** « Récapitulatif »: what was done, how hard it was and how long it took, before it is saved. */
export function RunRecap({ run, state, press, onQuit, workout, linked, onLinked, ...saving }: RunRecapProps) {
  const { plan, progress, rpe } = state;
  const failed = runFailedSets(runWords, plan, progress);
  const found = runFound(runWords, plan, progress);
  const spent = useTime(run, () => runMinutes(progress, Date.now()));
  const typed = progress.durationMinutes;
  const minutes = typed ?? spent;
  return (
    <section className="stack">
      <RunTitle onQuit={onQuit}>{texts("Run.Recap")}</RunTitle>
      {saving.refusal === "failed" && (
        <Alert kind="error" role="alert" title={common("Page.Failed")}>
          <p>{common("Page.Failed.Note")}</p>
        </Alert>
      )}
      {saving.refusal && saving.refusal !== "failed" && (
        <Alert kind="warn" role="alert">
          {texts(`Run.Problem.${saving.refusal}`)}
        </Alert>
      )}
      {failed.length > 0 && (
        <Alert kind="warn" role="status" title={texts("Run.Failed.Title")}>
          <ul>
            {failed.map((line, i) => (
              // biome-ignore lint/suspicious/noArrayIndexKey: two sets may have failed alike.
              <li key={i}>{line}</li>
            ))}
          </ul>
        </Alert>
      )}
      {found.length > 0 && <Found found={found} />}
      <ol className="run-list stack">
        {runRecap(runWords, plan, progress, run.source.movements, newId).map(({ title, score, tiles }, i) => (
          <li key={plan.parts[i]?.part.id} className="card stack-sm">
            <RunPartRow
              title={title}
              status={runPartStatus(runWords, plan, progress, i)}
              onOpen={() => press({ open: i })}
            />
            {score !== null && (
              <p>
                <strong>{score}</strong>
              </p>
            )}
            {tiles.length > 0 && (
              <TileRow>
                {tiles.map((tile, at) => (
                  // biome-ignore lint/suspicious/noArrayIndexKey: a movement may come twice.
                  <Tile key={at} {...tile} />
                ))}
              </TileRow>
            )}
          </li>
        ))}
      </ol>
      <RpeField optional value={rpe as Rpe | null} onChange={(value) => run.rate(value)} />
      <DurationCardView
        card={{
          counted: minutes === null ? null : { seconds: minutes * 60, origin: typed === null ? "run" : "typed" },
          watchSeconds: null,
        }}
        onChange={() => press("duration")}
      />
      {workout && <Watch workout={workout} linked={linked} onLinked={onLinked} />}
      <div className="actionbar actionbar-run">
        <Button look="primary" block busy={saving.saving} onClick={saving.onSave}>
          {texts("Run.Save")}
        </Button>
        {runScoredParts(plan, progress).length > 0 ? (
          <Button look="ghost" onClick={() => press("score")}>
            {texts("Run.Score.Back")}
          </Button>
        ) : (
          <Button look="ghost" onClick={() => press("home")}>
            {texts("Run.BackToParts")}
          </Button>
        )}
      </div>
    </section>
  );
}

function Found({ found }: { found: ReturnType<typeof runFound> }) {
  return (
    <Alert kind="pr" icon="i-star" role="status" title={found.map(({ text }) => text).join(" · ")}>
      {found.some(({ loadKg }) => loadKg) && <p>{texts("Run.Search.FoundText")}</p>}
    </Alert>
  );
}

const TAGS: Partial<Record<RecapTag["kind"], string>> = { adjusted: "tag tag-modified", failed: "tag tag-error" };

function Tile({ name, scheme, instead, tags }: RecapTile) {
  return (
    <li className="tile">
      <FigurePictogram movement={name} />
      <span className="tile-name">{name}</span>
      <span className="tile-scheme num">
        {scheme.map((line, i) => (
          <Fragment key={line}>
            {i > 0 && <br />}
            {line}
          </Fragment>
        ))}
      </span>
      {instead !== null && <span className="small muted">{instead}</span>}
      {tags.map(({ kind, text }) => (
        <span key={kind} className={TAGS[kind] ?? "tag"}>
          {text}
        </span>
      ))}
    </li>
  );
}

/** « Montre »: the workout goes with the session unless the athlete unticks it. */
function Watch({ workout, linked, onLinked }: Pick<RunRecapProps, "linked" | "onLinked"> & { workout: Workout }) {
  const id = useId();
  const { start, minutes } = workoutViewOf(workout, timeZone());
  const [hour = "", minute = ""] = start.split(":");
  const { sport, averageHeartRate } = workout;
  return (
    <section className="card stack-sm" aria-labelledby={id}>
      <PartHeading id={id}>{texts("Watch.Block")}</PartHeading>
      <Check checked={linked} onChange={onLinked}>
        {texts(
          "Run.Watch.Found",
          watchSource(workout.provider, null),
          texts("Watch.Time", String(Number(hour)), minute),
          String(minutes),
        )}
      </Check>
      <p className="hint">
        {sportName(sport)}
        {averageHeartRate !== null && ` · ${texts("Watch.Average", String(averageHeartRate))}`}
      </p>
    </section>
  );
}
