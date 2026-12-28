import { catalogues } from "../../catalogues";
import { timeZone } from "../../clock";
import { readMuscleReview, theSessionMap } from "../../data/muscles";
import { theHeavyDays, thePlanHistory } from "../../data/plan";
import { readDraft, runDraft } from "../../data/sessionDrafts";
import { allMovements, theAthlete } from "../../data/shared";
import { addDays, type Day } from "../../rules/days";
import { risesOf } from "../../rules/heavy-day";
import { localTime } from "../../rules/local-time";
import {
  NIGHT_BANDS_BASELINE_NIGHTS,
  NIGHT_BANDS_RECENT_NIGHTS,
  nightBandsRead,
  nightBandsWait,
} from "../../rules/night-bands";
import { toKnowShortNights } from "../../rules/to-know";
import { trendQueriesLoad } from "../../rules/trend-queries";
import { trendsFirstDay } from "../../rules/trends";
import { workoutQueriesRun, workoutQueriesWindow } from "../../rules/workout-queries";
import { isFollowed } from "../../run/phone";
import type { Database } from "../../storage/database";
import { nights, sessions, workouts } from "../../storage/tables";
import { planTexts } from "../../texts/texts";
import { idsIn } from "../sessions/readSessions";
import { connectedWatch } from "../sessions/watchData";

/** What the run of a session begins with; null without such a session. */
export async function readRun(data: Database, id: string, today: Day) {
  const session = await data.find(sessions, id);
  if (!session) return null;
  // The nights say something of a session of today only.
  const since = addDays(today, -(NIGHT_BANDS_RECENT_NIGHTS + NIGHT_BANDS_BASELINE_NIGHTS));
  const recent =
    session.performedOn === today ? await data.all(nights, "wake_date > ? and wake_date <= ?", since, today) : [];
  const movements = await allMovements(data);
  const reading = nightBandsRead(recent, today, timeZone());
  return {
    /** Said only once the bands are active. */
    shortNights: reading ? toKnowShortNights(recent, today) : null,
    source: {
      data,
      session,
      movements,
      athlete: await theAthlete(data),
      draft: await readDraft(data, runDraft(id)),
      isFollowed: await isFollowed(id),
      // A heavy day is known from the answers, which are asked before a plan of today only.
      rises:
        session.performedOn === today
          ? risesOf(session, {
              catalogue: catalogues.movements,
              movements,
              history: await thePlanHistory(data),
              heavyDays: await theHeavyDays(data),
              text: planTexts,
            })
          : [],
    },
    /** Fatigue and soreness are asked before a plan of today only. */
    isToday: session.performedOn === today,
    nights: reading,
    wait: reading ? null : nightBandsWait(recent, today),
    /** What « À savoir » reads before a plan of today. */
    history: session.performedOn === today ? await readHistory(data, today) : null,
  };
}

/** The muscle map, the estimated fatigue, and the load as « Charge 7 j » of the home page has it. */
async function readHistory(data: Database, today: Day) {
  const done = "is_planned = 0";
  const since = trendsFirstDay(today);
  const recent = await data.all(sessions, `${done} and performed_on >= ?`, since);
  const first = await data.all(
    sessions,
    `${done} and performed_on = (select min(performed_on) from sessions where ${done}) and performed_on < ?`,
    since,
  );
  const linked = await data.all(workouts, "session_id in (select id from sessions where performed_on >= ?)", since);
  return {
    map: await theSessionMap(data),
    fatigue: (await readMuscleReview(data, today)).fatigue,
    load: trendQueriesLoad([...recent, ...first], linked, today, false).trend,
  };
}

export type RunRead = NonNullable<Awaited<ReturnType<typeof readRun>>>;

/**
 * The watch connected and the workout to link to a run that ends now, among those the phone has; null before the end of
 * the run, and without a watch.
 */
export async function readRunWorkout(data: Database, id: string, startedAt: number | null) {
  const watch = startedAt === null ? null : await connectedWatch(data);
  if (startedAt === null || watch === null) return null;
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
  return { watch, found: workoutQueriesRun(id, started, ended, around, near, zone) };
}
