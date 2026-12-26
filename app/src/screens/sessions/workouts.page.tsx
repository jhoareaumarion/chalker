import { Fragment, useEffect, useState } from "react";
import { timeZone, useToday } from "../../clock";
import { Alert } from "../../components/Alert";
import { BackTitle } from "../../components/BackTitle";
import { Button } from "../../components/Button";
import { ButtonRow } from "../../components/ButtonRow";
import { DayHeading } from "../../components/DayHeading";
import { allMovements } from "../../data/shared";
import { useData } from "../../data/useData";
import { BACK, close, openInPlace } from "../../navigation";
import { page } from "../../page";
import type { Day } from "../../rules/days";
import { sessionDateHeading, sessionDateTime } from "../../rules/session-date";
import { sessionRowName } from "../../rules/session-rows";
import { watchSource } from "../../rules/watch-texts";
import { workoutIsCardio } from "../../rules/workout";
import { workoutQueriesUnlinked } from "../../rules/workout-queries";
import { workoutSessionOf } from "../../rules/workout-session";
import { workoutViewOf } from "../../rules/workout-view";
import { type Database, save } from "../../storage/database";
import { newId } from "../../storage/ids";
import { database } from "../../storage/storage";
import { sessions, workouts } from "../../storage/tables";
import { common, trainingTexts } from "../../texts/texts";
import { NoScreen } from "../NoScreen";
import { sportName } from "../run/words";
import { rowsOf } from "./readSessions";
import { connectedWatch, linkWorkout, readFreeWorkouts, type ShownWorkout } from "./watchData";
import { partWords, sessionTexts } from "./words";

// Workouts.cshtml: the workouts of the last 30 days that are linked to no session, to link one to this session, or to
// make a session of its own out of a cardio one.

/** Null without the watch or without such a done session. `today` has the list read again at midnight. */
async function readWorkouts(data: Database, id: string, _: Day) {
  const watch = await connectedWatch(data);
  const [row] = await rowsOf(data, "id = ? and is_planned = 0", id);
  if (watch === null || !row) return null;
  return {
    watch: watch.name,
    linked: row.watch !== null,
    name: sessionRowName(row, await allMovements(data), partWords),
    session: row.session,
    workouts: workoutQueriesUnlinked(await readFreeWorkouts(data, new Date()), new Date()),
  };
}

const dayShown = (day: Day) => sessionDateHeading(day, sessionTexts("Watch.Day"));

const kilometresShown = (distance: string) => `${distance} km`;

/** « Créer une séance »: a done session at the start of the workout, linked to it; false when it is no longer free. */
async function createSession(data: Database, id: string, zone: string) {
  let created: string | null = null;
  await data.changeIn(data.logbook.get(), async (read) => {
    const [workout] = await read(workouts, "id = ? and session_id is null", id);
    const session =
      workout &&
      workoutSessionOf(
        workout,
        zone,
        sportName(workout.sport),
        (sport, distance) => sessionTexts("Watch.Created", sport, kilometresShown(distance)),
        new Date().toISOString(),
        newId,
      );
    if (!workout || !session) return [];
    created = session.id;
    return [save(sessions, session), save(workouts, { ...workout, sessionId: session.id, dismissedSessionId: null })];
  });
  return created;
}

function Workouts({ id }: { id: string }) {
  const read = useData(readWorkouts, id, useToday());
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  // Linked meanwhile: its page says what it has.
  const linked = read?.linked === true;
  useEffect(() => {
    if (linked && !busy) openInPlace((address) => address === `/sessions/${id}/workouts`, `/sessions/${id}`);
  }, [linked, busy, id]);
  if (read === undefined) return null;
  if (read === null) {
    return (
      <div className="stack">
        <BackTitle href={BACK} title={common("Nav.Sessions")} />
        <NoScreen icon="i-sessions" />
      </div>
    );
  }
  const { watch, name, session, workouts: free } = read;
  const zone = timeZone();
  const act = async (work: (data: Database) => Promise<void>) => {
    setBusy(true);
    setFailed(false);
    try {
      await work(await database());
    } catch {
      setFailed(true);
      setBusy(false);
    }
  };
  // Back to the page of the session, which the list was opened from.
  const link = (workout: ShownWorkout) =>
    act(async (data) => {
      await linkWorkout(data, workout.id, id);
      close();
    });
  const create = (workout: ShownWorkout) =>
    act(async (data) => {
      const created = await createSession(data, workout.id, zone);
      if (created === null) setBusy(false);
      else openInPlace((address) => address === `/sessions/${id}/workouts`, `/sessions/${created}/rpe`);
    });
  const views = free.map((workout) => ({ workout, view: workoutViewOf(workout, zone) }));
  return (
    <div className="stack">
      <BackTitle href={BACK} title={sessionTexts("Watch.Link.Open", watch)} />
      <p>
        <For
          name={name}
          day={dayShown(session.performedOn).toLowerCase()}
          time={sessionDateTime(session.performedAt)}
        />
      </p>
      {failed && (
        <Alert kind="error" role="alert" title={common("Page.Failed")}>
          <p>{common("Page.Failed.Note")}</p>
        </Alert>
      )}
      {views.length === 0 ? (
        <div className="card stack-sm">
          <p>{sessionTexts("Watch.List.Empty", watch)}</p>
          <p className="muted small">{sessionTexts("Watch.List.Empty.Hint", watch)}</p>
        </div>
      ) : (
        <>
          <p className="muted small">{sessionTexts("Watch.List.Intro", watch)}</p>
          <ul className="stack-sm">
            {views.map(({ workout, view }, i) => {
              const day = dayShown(view.day);
              const spoken = day.toLowerCase();
              const sport = sportName(workout.sport);
              const cardio = workoutIsCardio(workout);
              const { averageHeartRate } = workout;
              return (
                <Fragment key={workout.id}>
                  {views[i - 1]?.view.day !== view.day && <DayHeading>{day}</DayHeading>}
                  <li className="card stack-sm">
                    <div>
                      <p>
                        <strong className="num">{view.start}</strong>
                        {" · "}
                        <strong>{sport}</strong>
                      </p>
                      <p className="muted small data-source">{watchSource(workout.provider, workout.device)}</p>
                    </div>
                    <p className="muted small num">
                      {[
                        sessionTexts("Watch.Minutes", String(view.minutes)),
                        ...(cardio && view.distance !== null ? [kilometresShown(view.distance)] : []),
                        ...(averageHeartRate === null ? [] : [sessionTexts("Watch.Average", String(averageHeartRate))]),
                      ].join(" · ")}
                    </p>
                    <ButtonRow>
                      <Button
                        small
                        icon="i-check"
                        disabled={busy}
                        name={sessionTexts(
                          "Watch.List.Link.Label",
                          watchSource(workout.provider, null),
                          sport,
                          spoken,
                          view.start,
                        )}
                        onClick={() => void link(workout)}
                      >
                        {trainingTexts("Watch.Link")}
                      </Button>
                      {cardio && (
                        <Button
                          small
                          look="ghost"
                          icon="i-plus"
                          disabled={busy}
                          name={sessionTexts("Watch.List.Create.Label", sport, spoken, view.start)}
                          onClick={() => void create(workout)}
                        >
                          {sessionTexts("Watch.Create")}
                        </Button>
                      )}
                    </ButtonRow>
                  </li>
                </Fragment>
              );
            })}
          </ul>
        </>
      )}
    </div>
  );
}

/** « À <name>, sam. 19 déc. à 10:00. », the name of the session in bold. */
function For({ name, day, time }: { name: string; day: string; time: string }) {
  const [before, after] = sessionTexts("Watch.List.For", "\u0000", day, time).split("\u0000");
  return (
    <>
      {before}
      <strong>{name}</strong>
      {after}
    </>
  );
}

export default page("/sessions/:id/workouts", Workouts);
