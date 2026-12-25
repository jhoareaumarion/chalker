import { timeZone } from "../../clock";
import { readDraft, runDraft } from "../../data/sessionDrafts";
import { allMovements, theAthlete } from "../../data/shared";
import { addDays, type Day } from "../../rules/days";
import { localTime } from "../../rules/local-time";
import {
  NIGHT_BANDS_BASELINE_NIGHTS,
  NIGHT_BANDS_RECENT_NIGHTS,
  nightBandsRead,
  nightBandsWait,
} from "../../rules/night-bands";
import { workoutQueriesRun, workoutQueriesWindow } from "../../rules/workout-queries";
import { isFollowed } from "../../run/phone";
import type { Database } from "../../storage/database";
import { nights, sessions, workouts } from "../../storage/tables";
import { idsIn } from "../sessions/readSessions";

/** What the run of a session begins with; null without such a session. */
export async function readRun(data: Database, id: string, today: Day) {
  const session = await data.find(sessions, id);
  if (!session) return null;
  // The nights say something of a session of today only.
  const since = addDays(today, -(NIGHT_BANDS_RECENT_NIGHTS + NIGHT_BANDS_BASELINE_NIGHTS));
  const recent =
    session.performedOn === today ? await data.all(nights, "wake_date > ? and wake_date <= ?", since, today) : [];
  const reading = nightBandsRead(recent, today, timeZone());
  return {
    source: {
      data,
      session,
      movements: await allMovements(data),
      athlete: await theAthlete(data),
      draft: await readDraft(data, runDraft(id)),
      isFollowed: await isFollowed(id),
    },
    /** Fatigue and soreness are asked before a plan of today only. */
    isToday: session.performedOn === today,
    nights: reading,
    wait: reading ? null : nightBandsWait(recent, today),
  };
}

export type RunRead = NonNullable<Awaited<ReturnType<typeof readRun>>>;

/** The workout to link to a run that ends now, among those the phone has; null when there is none. */
export async function readRunWorkout(data: Database, id: string, startedAt: number | null) {
  if (startedAt === null) return null;
  const zone = timeZone();
  const [started, ended] = [new Date(startedAt), new Date()];
  const { day } = localTime(started, zone);
  const { from, to, after, before } = workoutQueriesWindow(day, day, zone);
  const around = await data.all(sessions, "performed_on >= ? and performed_on <= ?", from, to);
  const near = await data.all(
    workouts,
    `(starts_at >= ? and starts_at <= ?) or session_id ${idsIn}`,
    after,
    before,
    JSON.stringify(around.map((session) => session.id)),
  );
  return workoutQueriesRun(id, started, ended, around, near, zone);
}
