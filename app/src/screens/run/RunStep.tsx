import type { ReactNode } from "react";
import { catalogues } from "../../catalogues";
import { timeZone } from "../../clock";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { LoadedBar } from "../../components/LoadedBar";
import { RoundBubbles } from "../../components/RoundBubbles";
import { RunBar } from "../../components/RunBar";
import { RunNext } from "../../components/RunNext";
import { RunScale } from "../../components/RunScale";
import { RunStepper } from "../../components/RunStepper";
import { RunTabs } from "../../components/RunTabs";
import { RunTime } from "../../components/RunTime";
import { RunVariant } from "../../components/RunVariant";
import { barbellPlatesSide } from "../../rules/barbell-plates";
import { Decimal } from "../../rules/decimal";
import { localTime } from "../../rules/local-time";
import { partTextDuration } from "../../rules/part-text";
import { runPlates } from "../../rules/run-model";
import { runBarKg, runCurrent, runGauge } from "../../rules/run-progress";
import {
  type RunAdvice,
  type RunStepView,
  runInterval,
  runPartTabs,
  runRounds,
  runStepView,
  runTimerText,
} from "../../rules/run-screen";
import { runLoading } from "../../rules/run-text";
import { runWords } from "../../run/words";
import { Gears } from "./Gears";
import { Reserves } from "./Reserves";
import { RunTitle } from "./RunTitle";
import { Stopped } from "./Stopped";
import { type RunScreenProps, useTime } from "./screen";
import { WodLines } from "./WodLines";
import { texts } from "./words";

/** The step being done: a set, a hold, a rest or a WOD. */
export function RunStep({ run, state, press, onQuit }: RunScreenProps) {
  const { plan, progress, stopped } = state;
  const view = runStepView(runWords, plan, progress);
  const { kind } = runCurrent(plan, progress).step;
  const rounds = runRounds(runWords, plan, progress);
  const { main, controls } = view;
  return (
    <section className="stack-sm">
      <RunTabs
        name={texts("Run.Parts")}
        tabs={runPartTabs(runWords, plan, progress).map(({ label, isDone, isChanged, ...tab }) => ({
          ...tab,
          name: label,
          done: isDone,
          changed: isChanged,
        }))}
        onOpen={(part) => press({ open: part })}
      />
      <Gauge run={run} state={state} />
      <div className="run-head">
        <RunTitle onQuit={onQuit}>{view.title}</RunTitle>
        {rounds && <RoundBubbles name={rounds.label} rounds={rounds.rounds} />}
        <Interval run={run} state={state} />
      </div>
      {stopped && <Stopped stopped={stopped} />}
      <div className="card stack-sm run-card" aria-live="polite">
        <p className="eyebrow">{view.phase}</p>
        {view.name !== null && <p className="run-name">{view.name}</p>}
        {view.variant && (
          <RunVariant place={view.variant.position} back={view.variant.back} onBack={() => press("unscale")} />
        )}
        {view.target && <p className={kind === "free" ? "run-target prewrap" : "run-target"}>{view.target}</p>}
        <Timer run={run} state={state} />
        <Reserves state={state} press={press} />
        <Corrections view={view} press={press}>
          {view.barLoadKg && <Bar run={run} state={state} loadKg={view.barLoadKg} />}
        </Corrections>
        {view.setUp && (
          <div className="stack-sm">
            <h2>{view.setUp.title}</h2>
            <ul className="run-steps-list">
              {view.setUp.movements.map((name) => (
                <li key={name}>{name}</li>
              ))}
            </ul>
            <SetUpGears run={run} state={state} part={view.setUp.part} />
          </div>
        )}
        {view.isSided && <p className="hint">{texts("Run.Side.Hint")}</p>}
        {(view.easier !== null || view.harder !== null) && (view.reps || view.load || view.variant || main) && (
          <Scale view={view} press={press} />
        )}
        {view.advice && <Advice advice={view.advice} press={press} />}
        {view.reserves && (
          <fieldset className="stack-sm">
            <legend>{texts("Run.Search.Question")}</legend>
            <ButtonRow>
              {view.reserves.map(({ reserve, text, label }) => (
                <Button key={reserve} name={label} onClick={() => press({ reserve })}>
                  {text}
                </Button>
              ))}
            </ButtonRow>
            <p className="muted small">{texts("Run.Search.Rule")}</p>
          </fieldset>
        )}
        {view.hint !== null && <p className="muted">{view.hint}</p>}
        {view.canStopSearch && (
          <Button small onClick={() => press("stopSearch")}>
            {texts("Run.Search.Stop")}
          </Button>
        )}
      </div>
      {kind === "wod" && <WodLines run={run} part={plan.parts[progress.part]?.part} />}
      {view.next && <RunNext title={texts("Run.Next")} {...view.next} />}
      <RunBar
        main={
          main && {
            text: main.text,
            timer: main.isTimer,
            disabled: main.isWaiting === true,
            onPress: () => press("main"),
          }
        }
        fail={view.canFail ? { text: runWords.run("Run.Failed"), onPress: () => press("fail") } : null}
        pause={
          view.clock && {
            text: texts(view.clock.isPaused ? "Run.Resume" : "Run.Pause"),
            paused: view.clock.isPaused,
            onPress: () => press("pause"),
          }
        }
        controls={
          controls && {
            undo: { text: texts("Run.Undo"), disabled: !controls.canUndo, onPress: () => press("undo") },
            pause: {
              text: texts(controls.isPaused ? "Run.Resume" : "Run.Pause"),
              paused: controls.isPaused,
              onPress: () => press("pause"),
            },
            more: { text: texts("Run.More"), disabled: !controls.canAddTime, onPress: () => press("more") },
            skip: { text: texts("Run.Skip"), disabled: !controls.canSkip, onPress: () => press("skip") },
          }
        }
      />
    </section>
  );
}

/** « 18:00/45:00 », and when it should end. */
function Gauge({ run, state: { plan, progress } }: Pick<RunScreenProps, "run" | "state">) {
  const text = useTime(run, () => {
    const now = Date.now();
    const gauge = runGauge(plan, progress, now);
    if (!gauge) return null;
    const { spent, total, endsAt } = gauge;
    const end = endsAt === null ? "" : localTime(new Date(endsAt), timeZone()).time.slice(0, 5);
    return JSON.stringify([spent, total, end]);
  });
  if (text === null) return null;
  const [spent, total, end] = JSON.parse(text) as [number, number | null, string];
  return (
    <RunTime
      name={texts("Run.Gauge")}
      planned={total === null ? null : { share: spent / total, end: texts("Run.Finish", end) }}
    >
      {total === null ? partTextDuration(spent) : `${partTextDuration(spent)}/${partTextDuration(total)}`}
    </RunTime>
  );
}

/** « Intervalle 4 sur 10 ». */
function Interval({ run, state: { plan, progress } }: Pick<RunScreenProps, "run" | "state">) {
  const text = useTime(run, () => {
    const place = runInterval(plan, progress, Date.now());
    return place && texts(`Run.Clock.${place.what}`, String(place.at), String(place.of));
  });
  return (
    text !== null && (
      <span className="tag" role="status">
        {text}
      </span>
    )
  );
}

function Timer({ run, state: { plan, progress } }: Pick<RunScreenProps, "run" | "state">) {
  const text = useTime(run, () => runTimerText(plan, progress, Date.now()));
  return (
    text !== null && (
      <p className="run-timer" role="timer">
        {text}
      </p>
    )
  );
}

type Press = RunScreenProps["press"];

/** The reps and the load of the set, and its bar under them. */
function Corrections({ view, press, children }: { view: RunStepView; press: Press; children: ReactNode }) {
  const { reps, load, name } = view;
  if (!reps && !load) return null;
  const names = (unit: string) => ({
    less: `${texts("Run.Less")} ${unit}, ${name}`,
    more: `${texts("Run.Plus")} ${unit}, ${name}`,
  });
  return (
    <div className="run-set">
      {reps && (
        <RunStepper
          value={reps.value}
          unit={reps.unit}
          changed={reps.isChanged}
          {...names(reps.unit)}
          onLess={() => press("lessReps")}
          onMore={() => press("moreReps")}
        />
      )}
      {load && (
        <RunStepper
          value={load.value}
          unit={load.unit}
          changed={load.isChanged}
          {...names(load.unit)}
          onLess={() => press("lessLoad")}
          onMore={() => press("moreLoad")}
        />
      )}
      {children}
    </div>
  );
}

function Bar({ run, state, loadKg }: Pick<RunScreenProps, "run" | "state"> & { loadKg: Decimal }) {
  const { plan, progress, blocks } = state;
  const barKg = runBarKg(plan, progress);
  const takenOut = runPlates(blocks, barKg, run.source.movements, catalogues.movements);
  const bar = Decimal.of(barKg);
  const side = barbellPlatesSide(loadKg, bar, takenOut) ?? [];
  return (
    <LoadedBar side={side.map((kg) => Number(kg.toString()))} name={runLoading(runWords, loadKg, bar, takenOut)} />
  );
}

/** What the next part needs, to bring it during the rest. */
function SetUpGears({ run, state, part }: Pick<RunScreenProps, "run" | "state"> & { part: number }) {
  const block = state.blocks[part];
  if (!block || block.equipment.length === 0) return null;
  return (
    <>
      <p className="eyebrow">{texts("Run.Equipment")}</p>
      <Gears run={run} state={state} equipment={block.equipment} steps={block.steps} />
    </>
  );
}

function Scale({ view: { easier, harder }, press }: { view: RunStepView; press: Press }) {
  return (
    <RunScale
      easier={
        easier === null ? null : { text: texts("Run.Scale.Easier"), movement: easier, onChoose: () => press("easier") }
      }
      harder={
        harder === null ? null : { text: texts("Run.Scale.Harder"), movement: harder, onChoose: () => press("harder") }
      }
    />
  );
}

/** After a failed attempt of a PR session. */
function Advice({ advice, press }: { advice: RunAdvice; press: Press }) {
  return (
    <Alert kind="warn" role="status" title={advice.title}>
      <p>{advice.text}</p>
      <ButtonRow>
        {advice.retry !== null && (
          <Button look="primary" onClick={() => press("retry")}>
            {advice.retry}
          </Button>
        )}
        {advice.lower.map(({ loadKg, text }, i) => (
          <Button
            key={text}
            look={advice.retry === null && i === 0 ? "primary" : undefined}
            onClick={() => press({ lower: loadKg })}
          >
            {text}
          </Button>
        ))}
        <Button onClick={() => press("endLift")}>{advice.stop}</Button>
      </ButtonRow>
    </Alert>
  );
}
