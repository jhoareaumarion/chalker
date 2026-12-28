import { Fragment, useId, useState } from "react";
import { timeZone } from "../../clock";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { Check } from "../../components/Check";
import { FigurePictogram } from "../../components/FigurePictogram";
import { PartHeading } from "../../components/PartHeading";
import type { Rpe } from "../../components/RpeChip";
import { RpeField } from "../../components/RpeField";
import { RunPartRow } from "../../components/RunPartRow";
import { TileRow } from "../../components/TileRow";
import { readings } from "../../readings/automatically";
import { runMinutes, runRatedSets, runScoredParts } from "../../rules/run-progress";
import { type RecapTag, type RecapTile, runFailedSets, runFound, runRecap } from "../../rules/run-recap";
import { runPartStatus } from "../../rules/run-screen";
import { watchSource, watchSpokenTime } from "../../rules/watch-texts";
import type { Workout } from "../../rules/workout";
import { workoutViewOf } from "../../rules/workout-view";
import type { RunSaved } from "../../run/openRun";
import { runWords } from "../../run/words";
import { newId } from "../../storage/ids";
import { common, trainingTexts } from "../../texts/texts";
import { DurationCardView } from "../correct/DurationCardView";
import type { ConnectedWatch } from "../sessions/watchData";
import { Reserves } from "./Reserves";
import { RunTitle } from "./RunTitle";
import { type RunScreenProps, useTime } from "./screen";
import { sportName, texts } from "./words";

export type RunRefusal = Exclude<RunSaved["problem"], null> | "failed";

export interface RunRecapProps extends RunScreenProps {
  /** The watch connected; null without one, and then nothing is said of it. */
  watch: ConnectedWatch | null;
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
export function RunRecap(props: RunRecapProps) {
  const { run, state, press, onQuit, watch, workout, linked, onLinked, ...saving } = props;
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
      {runRatedSets(plan, progress).length > 0 && (
        <div className="card stack">
          <Reserves state={state} press={press} />
        </div>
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
      {found.length > 0 && <Records found={found} />}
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
      {watch && <Watch watch={watch} workout={workout} linked={linked} onLinked={onLinked} />}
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

function Records({ found }: { found: ReturnType<typeof runFound> }) {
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

/** « Montre »: the workout goes with the session unless the athlete unticks it; until it is there, it is searched. */
function Watch({
  watch,
  workout,
  linked,
  onLinked,
}: Pick<RunRecapProps, "workout" | "linked" | "onLinked"> & { watch: ConnectedWatch }) {
  const id = useId();
  return (
    <section className="card stack-sm" aria-labelledby={id}>
      <PartHeading id={id}>{texts("Watch.Block")}</PartHeading>
      {workout ? <Found workout={workout} linked={linked} onLinked={onLinked} /> : <Search watch={watch} />}
    </section>
  );
}

function Found({ workout, linked, onLinked }: Pick<RunRecapProps, "linked" | "onLinked"> & { workout: Workout }) {
  const { start, minutes } = workoutViewOf(workout, timeZone());
  const { sport, averageHeartRate } = workout;
  return (
    <>
      <Check checked={linked} onChange={onLinked}>
        {texts(
          "Run.Watch.Found",
          watchSource(workout.provider, null),
          watchSpokenTime(trainingTexts, start),
          String(minutes),
        )}
      </Check>
      <p className="hint">
        {sportName(sport)}
        {averageHeartRate !== null && ` · ${texts("Watch.Average", String(averageHeartRate))}`}
      </p>
    </>
  );
}

/** Nothing is read by itself during a run: the athlete syncs the watch, then asks. */
function Search({ watch: { brand, name } }: { watch: ConnectedWatch }) {
  const [asked, setAsked] = useState<"no" | "searching" | "done">("no");
  const search = async () => {
    setAsked("searching");
    // What it brings shows by itself; what stops it is said on the page of the brand.
    await readings.now(brand).catch(() => {});
    setAsked("done");
  };
  const searching = asked === "searching";
  return (
    <>
      <p role="status">{asked === "done" ? texts("Run.Watch.NotYet", name) : texts(`Run.Watch.Sync.${brand}`)}</p>
      <ButtonRow>
        <Button icon="i-search" busy={searching} onClick={() => void search()}>
          {searching
            ? texts("Run.Watch.Searching", name)
            : asked === "done"
              ? texts("Run.Watch.Retry")
              : texts("Run.Watch.Search", name)}
        </Button>
      </ButtonRow>
    </>
  );
}
