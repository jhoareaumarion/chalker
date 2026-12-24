import { catalogues } from "../../catalogues";
import { readOffers } from "../../data/records";
import { allMovements, allRecords, theAthlete } from "../../data/shared";
import { addDays, type Day } from "../../rules/days";
import { liftPageOf } from "../../rules/lift-page";
import { prAttemptsPageOf } from "../../rules/pr-attempts-page";
import { prAttemptsReaderLoad } from "../../rules/pr-attempts-reader";
import { prBoardOf } from "../../rules/pr-board";
import type { PrRetestsTraining } from "../../rules/pr-retests";
import { progressPageOf } from "../../rules/progress-page";
import { PRS_TO_ATTEMPT_WEEKS_READ } from "../../rules/prs-to-attempt";
import type { Database } from "../../storage/database";
import { bodyWeights, dismissals, sessions } from "../../storage/tables";

// What the pages of « Haltéro » read, then work out with the rules.

/** The first day of the sets that a PR to attempt is estimated from. */
const attemptsSince = (today: Day) => addDays(today, -PRS_TO_ATTEMPT_WEEKS_READ * 7);

const movementList = async (data: Database) => [...(await allMovements(data)).values()];

const doneSince = (data: Database, since: Day, today: Day) =>
  data.all(sessions, "is_planned = 0 and performed_on >= ? and performed_on <= ?", since, today);

/** What the estimates of the PRs to attempt are read from. */
const attemptsData = async (data: Database, today: Day) => ({
  records: await allRecords(data),
  movements: await movementList(data),
  dismissals: await data.all(dismissals),
  sessions: await doneSince(data, attemptsSince(today), today),
});

export async function readBoard(data: Database, today: Day) {
  const read = await attemptsData(data, today);
  const attempts = prAttemptsReaderLoad(read, catalogues.movements, today);
  return {
    groups: prBoardOf(read.records, read.movements, catalogues.movements, attempts),
    showsProgress: (await theAthlete(data)).showsWeightWithPrs,
    offers: (await readOffers(data)).length,
  };
}

/**
 * What each done session up to a day trained, a row a lift: a lift to retest looks further back than the sets of the
 * estimates, over years, and whole sessions would be slow. As `retestCandidatesTrainings` reads them.
 */
const trainings = {
  async read(
    query: Parameters<typeof sessions.read>[0],
    where: string,
    values: Parameters<typeof sessions.read>[2],
  ): Promise<readonly PrRetestsTraining[]> {
    const done = `is_planned = 0 and ${where}`;
    const rows = await query(
      `select s.id, s.performed_on, x.movement_id as lift, 0 as renfo
         from (select id, performed_on from sessions where ${done}) s
         join session_parts p on p.session_id = s.id and p.type = 'strength'
         join strength_sets x on x.part_id = p.id and x.is_warmup = 0
       union all
       select s.id, s.performed_on, j.value, 1
         from (select id, performed_on, planned_lifts from sessions where ${done}) s, json_each(s.planned_lifts) j`,
      [...values, ...values],
    );
    return rows.map((row) => ({
      sessionId: String(row.id),
      on: String(row.performed_on),
      liftId: String(row.lift),
      renfo: row.renfo === 1,
    }));
  },
};

export async function readAttempts(data: Database, today: Day) {
  const read = await attemptsData(data, today);
  const plans = await data.all(sessions, "is_planned = 1 and performed_on >= ?", today);
  return prAttemptsPageOf(
    {
      ...read,
      sessions: [...read.sessions, ...plans],
      trainings: await data.all(trainings, "performed_on <= ?", today),
    },
    catalogues.movements,
    today,
  );
}

/** Null when there is no such lift. */
export async function readLift(data: Database, liftId: string, reps: string, today: Day) {
  const athlete = await theAthlete(data);
  const read = {
    ...(await attemptsData(data, today)),
    weights: await data.all(bodyWeights),
    showsWeight: athlete.showsWeightWithPrs,
  };
  return liftPageOf(read, catalogues.movements, today, liftId, Number(reps));
}

/** Null when the athlete hid their weight: the page is then not there. */
export async function readProgress(data: Database) {
  if (!(await theAthlete(data)).showsWeightWithPrs) return null;
  return progressPageOf(
    await allRecords(data),
    await movementList(data),
    catalogues.movements,
    await data.all(bodyWeights),
  );
}

export async function readLifts(data: Database) {
  return { movements: await movementList(data), showsProgress: (await theAthlete(data)).showsWeightWithPrs };
}
