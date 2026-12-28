import { catalogues } from "../catalogues";
import type { Day } from "../rules/days";
import { isHeavyDay } from "../rules/heavy-day";
import { type MovementChoices, newMovementChoices } from "../rules/movement-choices";
import { placeCatalogueFindArea } from "../rules/place-catalogue-rules";
import { PLAN_HISTORY_SESSIONS, planHistory } from "../rules/plan-loads";
import { type Plan, type PlanSetup, planForLifts, planForSkills } from "../rules/plan-proposal";
import type { Session } from "../rules/session";
import type { StepsProposal } from "../rules/steps-flow";
import type { Database } from "../storage/database";
import type { Kind } from "../storage/tables";
import { sessionFeelings, sessions } from "../storage/tables";
import { planTexts } from "../texts/texts";
import { allMovements, allRecords, shared, theAthlete } from "./shared";
import { theSkillProgress } from "./skills";

/** What the athlete can choose from, the movements they added included. */
export const theMovementChoices: (data: Database) => Promise<MovementChoices> = shared(async (data) =>
  newMovementChoices((await allMovements(data)).values(), catalogues.movements),
);

const doneFromPlans: Pick<Kind<string>, "read"> = {
  read: async (query) =>
    (
      await query(
        `select id from sessions where is_planned = 0 and id in (select session_id from planned_sets)
          order by performed_on desc, performed_at desc, created_at desc limit ${PLAN_HISTORY_SESSIONS}`,
        [],
      )
    ).map(({ id }) => String(id)),
};

/**
 * The last plans done, `planHistory` of every session: the database chooses them, the others are not read. Their ids are
 * read first: SQLite would choose them again for each table of a session.
 */
export const thePlanHistory: (data: Database) => Promise<readonly Session[]> = shared(async (data) =>
  planHistory(
    await data.all(sessions, "id in (select value from json_each(?))", JSON.stringify(await data.all(doneFromPlans))),
  ),
);

/** The ids of the sessions done on a heavy day: what was missed there does not count. */
export const theHeavyDays: (data: Database) => Promise<ReadonlySet<string>> = shared(
  async (data) => new Set((await data.all(sessionFeelings)).filter(isHeavyDay).map(({ id }) => id)),
);

/** What a session is proposed from, whatever it is for. */
export async function readPlanSetup(data: Database, today: Day): Promise<PlanSetup> {
  return {
    data: {
      catalogue: catalogues.movements,
      movements: await allMovements(data),
      records: await allRecords(data),
      history: await thePlanHistory(data),
      heavyDays: await theHeavyDays(data),
      today,
    },
    choices: await theMovementChoices(data),
    tree: catalogues.skills,
    progress: await theSkillProgress(data),
    athlete: await theAthlete(data),
    warmupEnabled: true,
    text: planTexts,
  };
}

/** What a proposal is asked for: `types` has a type by skill, « base », when one was chosen. */
export type PlanAsked = Pick<StepsProposal, "skills" | "types" | "lifts" | "area">;

/** The plan for what is asked; null when the choice is refused, or its area is gone. */
export async function readPlan(data: Database, asked: PlanAsked, today: Day): Promise<Plan | null> {
  const area = placeCatalogueFindArea(catalogues.places, asked.area);
  if (asked.area !== null && !area) return null;
  const setup = await readPlanSetup(data, today);
  return asked.lifts.length > 0
    ? planForLifts(setup, asked.lifts, area)
    : planForSkills(setup, asked.skills, asked.types, area);
}
