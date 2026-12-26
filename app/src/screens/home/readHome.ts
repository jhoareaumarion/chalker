import { catalogues } from "../../catalogues";
import { theLiftingSessions } from "../../data/lifting";
import { readMuscleReview } from "../../data/muscles";
import { readOffers } from "../../data/records";
import { allMovements, allRecords, theAthlete } from "../../data/shared";
import { theSkillProgress } from "../../data/skills";
import { watchGave } from "../../data/watch";
import { athleteInMyOrder } from "../../rules/athlete";
import { classOf, nextClass } from "../../rules/bookings";
import { addDays, type Day } from "../../rules/days";
import { formeOf } from "../../rules/forme";
import { homeMusclesOf, homeSkillOf } from "../../rules/home-progression";
import { homeStrengthOf } from "../../rules/home-strength";
import { homeToDoOf } from "../../rules/home-to-do";
import { MOVEMENT_CATALOGUE_MUSCLES } from "../../rules/movement-catalogue-rules";
import { prAttemptsReaderLoad, prAttemptsReaderPlanHolding } from "../../rules/pr-attempts-reader";
import { PRS_TO_ATTEMPT_WEEKS_READ } from "../../rules/prs-to-attempt";
import { retestCandidatesLoad } from "../../rules/retest-candidates";
import { compareText } from "../../rules/strings";
import { trendsFirstDay } from "../../rules/trends";
import type { Database } from "../../storage/database";
import { bookings, dismissals, nights, sessions, workouts } from "../../storage/tables";
import type { HomeForce } from "./HomeProgression";

/** The done sessions read whole: those of the PRs to attempt, the longest period; « Forme » takes eight weeks. */
const recentSince = (today: Day) => addDays(today, -PRS_TO_ATTEMPT_WEEKS_READ * 7);

/** How far back the nights of « Forme » are read: the 7 last ones and the 28 before. */
const NIGHTS_READ_DAYS = 35;

/** What Accueil shows on this day. */
export async function readHome(data: Database, today: Day) {
  const movements = await allMovements(data);
  const athlete = await theAthlete(data);
  const records = await allRecords(data);
  // Each query takes the period its rule reads; what looks at every year reads the lifting alone (data/lifting.ts).
  const plans = await data.all(sessions, "is_planned = 1");
  const recent = await data.all(sessions, "is_planned = 0 and performed_on >= ?", recentSince(today));
  const first = await data.all(
    sessions,
    "is_planned = 0 and performed_on = (select min(performed_on) from sessions where is_planned = 0)",
  );
  const past = recent.filter((s) => s.performedOn <= today);
  const listed = [...movements.values()];
  const lifting = await theLiftingSessions(data);
  const offers = (await readOffers(data)).length;

  // Without a watch app, only « Séances » and « Charge 7 j » show.
  const recentNights = await data.all(nights, "wake_date > ?", addDays(today, -NIGHTS_READ_DAYS));
  const linked = await data.all(
    workouts,
    "session_id in (select id from sessions where performed_on >= ?)",
    trendsFirstDay(today),
  );
  const watch = recentNights.length > 0 || linked.length > 0 || (await watchGave(data));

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
    retestCandidatesLoad(lifting, records, listed, catalogues.movements, today),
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
  // « Forme » counts from the first session ever, which the recent ones may not hold.
  const counted = [...past, ...first.filter((s) => s.performedOn < recentSince(today))];

  const toDo = homeToDoOf([...plans, ...past], today);
  const booked = await data.all(bookings);

  return {
    movements,
    completed: listed
      .filter((m) => m.createdByAthleteId !== null && m.completedAt !== null && m.completionSeenAt === null)
      .sort((a, b) => compareText(a.nameKey, b.nameKey)),
    toDo,
    /** The class of the session of today, and the next one, prepared or not; the others are in « Séances ». */
    shownClass: toDo.shown && classOf(booked, toDo.shown, today),
    next: nextClass(booked, [...plans, ...recent], toDo.shown, today),
    offers,
    forme: formeOf(counted, linked, recentNights, today, athlete.weeklyTarget, watch),
    force,
    skills: homeSkillOf(await theSkillProgress(data), skillsets, catalogues.skills.all.length),
    muscles: homeMusclesOf(await readMuscleReview(data, today), MOVEMENT_CATALOGUE_MUSCLES),
  };
}
