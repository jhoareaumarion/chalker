import { catalogues } from "../../catalogues";
import { readMuscleReview } from "../../data/muscles";
import { allMovements, allRecords, theAthlete } from "../../data/shared";
import { theSkillProgress } from "../../data/skills";
import { athleteInMyOrder } from "../../rules/athlete";
import { automaticPrsOffersOf } from "../../rules/automatic-prs";
import { addDays, type Day } from "../../rules/days";
import { formeOf } from "../../rules/forme";
import { homeMusclesOf, homeSkillOf } from "../../rules/home-progression";
import { homeStrengthOf } from "../../rules/home-strength";
import { homeToDoOf } from "../../rules/home-to-do";
import { MOVEMENT_CATALOGUE_MUSCLES } from "../../rules/movement-catalogue-rules";
import { prAttemptsReaderLoad, prAttemptsReaderPlanHolding } from "../../rules/pr-attempts-reader";
import { retestCandidatesLoad } from "../../rules/retest-candidates";
import { compareText } from "../../rules/strings";
import type { Database } from "../../storage/database";
import { dismissals, nights, sessions, workouts } from "../../storage/tables";
import type { HomeForce } from "./HomeProgression";

/** How far back the nights of « Forme » are read: the 7 last ones and the 28 before. */
const NIGHTS_READ_DAYS = 35;

/** What Accueil shows on this day. */
export async function readHome(data: Database, today: Day) {
  const movements = await allMovements(data);
  const athlete = await theAthlete(data);
  const records = await allRecords(data);
  const plans = await data.all(sessions, "is_planned = 1");
  // The offers and the lifts to retest are worked out from the whole history, as on the site.
  const done = await data.all(sessions, "is_planned = 0");
  const past = done.filter((s) => s.performedOn <= today);
  const listed = [...movements.values()];
  const lifts = new Set(listed.filter((m) => m.isLift).map((m) => m.id));
  const offers = done.reduce((count, s) => count + automaticPrsOffersOf(s, records, lifts).length, 0);

  // A watch app is known by what it gave: without a night or a workout, only « Séances » and « Charge 7 j » show.
  const recentNights = await data.all(nights, "wake_date > ?", addDays(today, -NIGHTS_READ_DAYS));
  const linked = await data.all(workouts, "session_id is not null");
  const watch =
    recentNights.length > 0 ||
    linked.length > 0 ||
    (await data.all(nights, "id in (select id from nights limit 1)")).length > 0 ||
    (await data.all(workouts, "id in (select id from workouts limit 1)")).length > 0;

  const attempts =
    records.length === 0
      ? []
      : prAttemptsReaderLoad(
          { sessions: past, records, movements: listed, dismissals: await data.all(dismissals) },
          catalogues.movements,
          today,
        );
  const strength = homeStrengthOf(
    records,
    attempts,
    retestCandidatesLoad(past, records, listed, catalogues.movements, today),
    plans.some((s) => s.performedOn === today),
    offers,
    today,
  );
  let force: HomeForce | null = null;
  if (strength) {
    const held = strength.kind === "attempt" ? attempts[0] : undefined;
    const plan = held ? prAttemptsReaderPlanHolding(plans, today, held.liftId, held.attempts) : null;
    force = {
      strength,
      lift: movements.get(strength.liftId)?.name ?? "",
      planned: plan && { sessionId: plan.id, on: plan.performedOn },
    };
  }

  const skillsets = athleteInMyOrder(athlete, catalogues.skills.skillsets);

  return {
    movements,
    completed: listed
      .filter((m) => m.createdByAthleteId !== null && m.completedAt !== null && m.completionSeenAt === null)
      .sort((a, b) => compareText(a.nameKey, b.nameKey)),
    toDo: homeToDoOf([...plans, ...past], today),
    offers,
    forme: formeOf(past, linked, recentNights, today, athlete.weeklyTarget, watch),
    force,
    skills: homeSkillOf(await theSkillProgress(data), skillsets, catalogues.skills.all.length),
    muscles: homeMusclesOf(await readMuscleReview(data, today), MOVEMENT_CATALOGUE_MUSCLES),
  };
}
