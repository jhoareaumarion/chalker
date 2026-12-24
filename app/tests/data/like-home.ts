import { catalogues } from "../../src/catalogues";
import { allAchievements, allMovements, allRecords, theAthlete } from "../../src/data/shared";
import { automaticPrsOffers } from "../../src/rules/automatic-prs";
import type { Day } from "../../src/rules/days";
import { formeOf } from "../../src/rules/forme";
import { muscleReviewLoad } from "../../src/rules/muscle-review";
import { prAttemptsReaderLoad } from "../../src/rules/pr-attempts-reader";
import { retestCandidatesLoad } from "../../src/rules/retest-candidates";
import { newSkillProgress } from "../../src/rules/skill-progress";
import { trendQueriesFirstDone } from "../../src/rules/trend-queries";
import type { Database } from "../../src/storage/database";
import { dismissals, nights, sessions, workouts } from "../../src/storage/tables";

// As much as the home page reads and works out, in the plainest way: everything, whole. For the measures only.

export const readLikeHome = async (data: Database) => ({
  movements: await allMovements(data),
  records: await allRecords(data),
  athlete: await theAthlete(data),
  achievements: await allAchievements(data),
  sessions: await data.all(sessions),
  workouts: await data.all(workouts),
  nights: await data.all(nights),
  dismissals: await data.all(dismissals),
});

export function workOutLikeHome(read: Awaited<ReturnType<typeof readLikeHome>>, today: Day) {
  const { records } = read;
  const movements = [...read.movements.values()];
  const lifts = new Set(movements.filter((m) => m.isLift).map((m) => m.id));
  const map = {
    catalogue: catalogues.movements,
    movements: read.movements,
    records,
    withWarmups: true,
    ratiosFor: () => ({}),
  };
  const levels = Object.fromEntries(read.achievements.map((a) => [a.skillKey, a.level]));
  const firstDone = trendQueriesFirstDone(read.sessions, today);
  return {
    offers: automaticPrsOffers(read.sessions, records, lifts),
    attempts: prAttemptsReaderLoad({ ...read, movements }, catalogues.movements, today),
    retests: retestCandidatesLoad(read.sessions, records, movements, catalogues.movements, today),
    forme: formeOf(read.sessions, read.workouts, read.nights, today, read.athlete.weeklyTarget, true),
    muscles: muscleReviewLoad(firstDone, read.sessions, map, today, ["quads", "lats"]),
    skills: newSkillProgress(catalogues.skills, levels),
  };
}
