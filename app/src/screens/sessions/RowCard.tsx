import { memo } from "react";
import { timeZone, useToday } from "../../clock";
import { ChangedValue } from "../../components/ChangedValue";
import { MovementTile } from "../../components/MovementTile";
import { PartTiles } from "../../components/PartTiles";
import { RateChip } from "../../components/RateChip";
import { type Rpe, RpeChip } from "../../components/RpeChip";
import { RunChip } from "../../components/RunChip";
import { SessionCard } from "../../components/SessionCard";
import { ZoneBar, type ZoneBarProps } from "../../components/ZoneBar";
import type { Movements } from "../../rules/movement";
import { movementTilesOf, type MovementTile as Tile } from "../../rules/movement-tiles";
import { partTextTitle } from "../../rules/part-text";
import type { SessionPart } from "../../rules/session";
import { sessionLoadMinutes } from "../../rules/session-load";
import { sessionPartWritten } from "../../rules/session-part-view";
import {
  type SessionRow,
  sessionRowAsksRating,
  sessionRowDifferencesOf,
  sessionRowIsModified,
  sessionRowLoad,
  sessionRowName,
  sessionRowScores,
} from "../../rules/session-rows";
import { type SetEffortView, setEffortViewOf } from "../../rules/set-effort-view";
import { zoneStackOf } from "../../rules/watch-block";
import { watchCardLine, watchSource, zoneStackLabel } from "../../rules/watch-texts";
import { type Workout, workoutCardioDose } from "../../rules/workout";
import { isRunOffered } from "../../run/offered";
import { Proposal } from "./Proposal";
import { Scores } from "./Scores";
import type { ShownWorkout } from "./watchData";
import { dateShown, partWords, pillOf, sessionTexts } from "./words";

export interface RowCardProps {
  row: SessionRow;
  movements: Movements;
  /** It holds the best attempt of a version of a benchmark, said in its history. */
  best?: boolean;
  /** A workout of the watch that may be this session. */
  proposal?: ShownWorkout | undefined;
}

/** A session in the list: _SessionCard.cshtml. */
export const RowCard = memo(function RowCard({ row, movements, best, proposal }: RowCardProps) {
  const { session, parts, watch } = row;
  const scores = sessionRowScores(row, movements, partWords);
  const today = useToday();
  const asks = sessionRowAsksRating(row, today);
  const runs = isRunOffered(session, today);
  const band = scores.length > 0 || session.rpe !== null || asks || runs;
  return (
    <SessionCard
      href={`#/sessions/${session.id}`}
      level="h2"
      title={sessionRowName(row, movements, partWords)}
      day={dateShown(session.performedOn)}
      planned={session.isPlanned}
      modified={sessionRowIsModified(row)}
      {...(best && { tag: <span className="tag tag-pr">{sessionTexts("Cmp.Best.Tag")}</span> })}
      {...(watch && { source: watchSource(watch.provider, watch.device) })}
      band={
        <>
          {band && (
            <Scores scores={scores}>
              {runs && (
                <RunChip
                  href={`#/sessions/${session.id}/run`}
                  session={sessionRowName(row, movements, partWords)}
                  day={dateShown(session.performedOn)}
                />
              )}
              {session.rpe !== null && <RpeChip rpe={session.rpe as Rpe} />}
              {asks && (
                <RateChip
                  href={`#/sessions/${session.id}/rpe`}
                  session={sessionRowName(row, movements, partWords)}
                  day={dateShown(session.performedOn)}
                />
              )}
            </Scores>
          )}
          {watch && <Watched workout={watch} load={sessionRowLoad(row)} />}
          {proposal && (
            <Proposal
              workout={proposal}
              sessionId={session.id}
              zone={timeZone()}
              onCardOf={sessionRowName(row, movements, partWords)}
            />
          )}
        </>
      }
    >
      {parts.map((part) => (
        <PartOfCard key={part.id} row={row} part={part} movements={movements} />
      ))}
    </SessionCard>
  );
});

/** The linked workout, in a line and a bar. */
function Watched({ workout, load }: { workout: Workout; load: number | null }) {
  const zones = zoneStackOf(workout);
  const minutes = sessionLoadMinutes(workout.durationSeconds);
  return (
    <div className="stack-sm">
      <p className="muted small num">{watchCardLine(sessionTexts, minutes, load, workoutCardioDose(workout))}</p>
      {zones && (
        <ZoneBar
          name={zoneStackLabel(sessionTexts, zones)}
          zones={
            zones.zones.map(({ number, minutes: spent }) => ({ zone: number, minutes: spent })) as ZoneBarProps["zones"]
          }
        />
      )}
    </div>
  );
}

function PartOfCard({ row, part, movements }: Pick<RowCardProps, "row" | "movements"> & { part: SessionPart }) {
  const { maxes } = row;
  const tiles = movementTilesOf<SetEffortView>(
    part,
    movements,
    ({ movementId, reps, loadKg }) => {
      const max = maxes[movementId];
      return max ? setEffortViewOf(reps, loadKg, max.max.loadKg) : null;
    },
    partWords,
    sessionRowDifferencesOf(row, part),
  );
  return (
    <PartTiles title={partTextTitle(partWords, part)} lines={sessionPartWritten(part)}>
      {tiles.length > 0 &&
        tiles.map((tile, at) => (
          <MovementTile
            // biome-ignore lint/suspicious/noArrayIndexKey: a movement may come twice.
            key={at}
            movement={tile.name}
            name={changed(tile.name, tile.nameChanged)}
            scheme={<Scheme tile={tile} />}
            effort={tile.effort ? pillOf(tile.effort) : undefined}
          />
        ))}
    </PartTiles>
  );
}

const changed = (value: string, is: boolean) => (is ? <ChangedValue value={value} /> : value);

function Scheme({ tile: { scheme, schemeChanged, side, extra, extraChanged } }: { tile: Tile<unknown> }) {
  return (
    <>
      {changed(scheme, schemeChanged)}
      {side && (
        <>
          <br />
          {side}
        </>
      )}
      {extra && (
        <>
          {" · "}
          {changed(extra, extraChanged)}
        </>
      )}
    </>
  );
}
