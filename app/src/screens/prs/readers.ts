import { catalogues } from "../../catalogues";
import { readOffers } from "../../data/records";
import { allMovements, allRecords, theAthlete } from "../../data/shared";
import { addDays, type Day } from "../../rules/days";
import { liftPageOf } from "../../rules/lift-page";
import { prAttemptsPageOf } from "../../rules/pr-attempts-page";
import { prAttemptsReaderLoad } from "../../rules/pr-attempts-reader";
import { prBoardOf } from "../../rules/pr-board";
import { progressPageOf } from "../../rules/progress-page";
import { PRS_TO_ATTEMPT_WEEKS_READ } from "../../rules/prs-to-attempt";
import { retestCandidatesSince } from "../../rules/retest-candidates";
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

export async function readAttempts(data: Database, today: Day) {
  const records = await allRecords(data);
  const movements = await movementList(data);
  // A lift to retest has been trained since its PR: further back than the sets of the estimates.
  const retests = retestCandidatesSince(records, movements, catalogues.movements, today);
  const since = retests && retests < attemptsSince(today) ? retests : attemptsSince(today);
  const read = {
    records,
    movements,
    dismissals: await data.all(dismissals),
    sessions: [
      ...(await doneSince(data, since, today)),
      ...(await data.all(sessions, "is_planned = 1 and performed_on >= ?", today)),
    ],
  };
  return prAttemptsPageOf(read, catalogues.movements, today);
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
