import { catalogues } from "../../catalogues";
import { AdjustedValue } from "../../components/AdjustedValue";
import { Alert } from "../../components/Alert";
import { Button } from "../../components/Button";
import { FeelLine } from "../../components/FeelLine";
import { RunPartRow } from "../../components/RunPartRow";
import { MOVEMENT_CATALOGUE_IMPLEMENT_NAMES, MOVEMENT_CATALOGUE_MUSCLES } from "../../rules/movement-catalogue-rules";
import { runPartStatus } from "../../rules/run-screen";
import { runChange } from "../../rules/run-text";
import { sessionEquipmentFor } from "../../rules/session-equipment";
import { toKnowLastNight, toKnowOf } from "../../rules/to-know";
import { runHoldsRise } from "../../run/openRun";
import { runWords } from "../../run/words";
import { NoDrop } from "../NoDrop";
import { Gears } from "./Gears";
import { HeavyDay } from "./HeavyDay";
import { KINDS, Prep } from "./Prep";
import { RunTitle } from "./RunTitle";
import type { RunRead } from "./readRun";
import type { RunScreenProps } from "./screen";
import { texts } from "./words";

/**
 * « Ta séance »: what the run is made of, before it begins and each time the athlete comes back to its parts. `onNotify`
 * turns the notifications on, and is null when they are.
 */
export function RunStart({
  run,
  state,
  press,
  onQuit,
  nights,
  wait,
  history,
  shortNights,
  onNotify,
  onFeel,
}: RunScreenProps &
  Pick<RunRead, "nights" | "wait" | "history" | "shortNights"> & {
    onNotify: (() => void) | null;
    /** Back to « Ton ressenti »; null when it is not asked, or no more. */
    onFeel: (() => void) | null;
  }) {
  const { plan, progress, adjustment, adjusted, blocks, lost, feeling } = state;
  const { movements } = run.source;
  const isBegun = progress.startedAt !== null;
  const suggestion = nights?.suggestion ?? "none";
  const suggested = !isBegun && adjustment === null && suggestion !== "none" ? suggestion : null;
  // Of the session as adjusted: an active recovery works no muscle of the plan.
  const slept = { reading: nights, shortNights };
  const findings =
    history && !isBegun
      ? toKnowOf(adjusted.session.parts, history.map, history, MOVEMENT_CATALOGUE_MUSCLES, slept)
      : [];
  const equipment = sessionEquipmentFor(
    adjusted.session,
    movements,
    catalogues.movements,
    MOVEMENT_CATALOGUE_IMPLEMENT_NAMES,
  );
  return (
    <section className="stack">
      <RunTitle onQuit={onQuit}>{texts("Run.Title")}</RunTitle>
      {lost && (
        <Alert kind="warn" role="alert">
          {texts(lost === "changed" ? "Run.Problem.changed" : "Run.Lost.unreadable")}
        </Alert>
      )}
      <p className="muted">{texts("Run.Kept")}</p>
      <NoDrop area={adjusted.session.areaKey} />
      {isBegun && onNotify && (
        <Alert>
          <span className="stack-sm">
            <span>{texts("Run.Notify.Off")}</span>
            <Button small onClick={onNotify}>
              {texts("Run.Notify.Ask")}
            </Button>
          </span>
        </Alert>
      )}
      {onFeel && <FeelLine fatigue={feeling?.fatigue ?? null} soreness={feeling?.soreness ?? null} onEdit={onFeel} />}
      {!isBegun && run.source.rises.length > 0 && runHoldsRise(state) && (
        <HeavyDay
          feeling={feeling}
          rises={run.source.rises}
          isKept={state.keepsPlan}
          movements={movements}
          onKeep={(keeps) => run.keepPlan(keeps)}
        />
      )}
      <Prep
        nights={nights}
        wait={wait}
        applied={adjustment}
        onCancel={isBegun ? null : () => run.adjust(null)}
        findings={findings}
        shortNights={isBegun ? null : toKnowLastNight(slept)}
        movements={movements}
      />
      {equipment.length > 0 && (
        <div className="card stack-sm">
          <h2>{texts("Run.Equipment")}</h2>
          <Gears
            run={run}
            state={state}
            equipment={equipment}
            steps={blocks.flatMap((block) => block.steps)}
            onBar={(bar) => press({ bar })}
          />
        </div>
      )}
      {adjusted.replaced.length > 0 && (
        <ol className="run-list stack-sm" aria-label={texts("Prep.Replaced")}>
          {adjusted.replaced.map((name) => (
            <li key={name} className="card prep-off">
              <h3>{name}</h3>
            </li>
          ))}
        </ol>
      )}
      <ol className="run-list stack-sm">
        {plan.parts.map(({ part, title }, i) => (
          <li key={part.id}>
            <RunPartRow
              title={title}
              status={runPartStatus(runWords, plan, progress, i)}
              onOpen={() => press({ open: i })}
            />
            {adjusted.changes
              .filter((change) => change.part.id === part.id)
              .map((change) => {
                const { name, from, to } = runChange(runWords, change, movements);
                return (
                  <p key={`${name}${from}${to}`} className="muted">
                    {name} <AdjustedValue from={from} to={to} />
                  </p>
                );
              })}
          </li>
        ))}
      </ol>
      <div className="actionbar actionbar-run">
        {suggested && (
          <Button look="primary" block onClick={() => run.adjust(suggested)}>
            {texts(`Prep.Do.${KINDS[suggested]}`)}
          </Button>
        )}
        <Button look={suggested ? undefined : "primary"} block onClick={() => press("begin")}>
          {texts(isBegun ? "Run.Again" : suggested ? "Prep.Begin.Anyway" : "Run.Begin")}
        </Button>
      </div>
    </section>
  );
}
