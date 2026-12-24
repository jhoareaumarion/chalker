import { catalogues } from "../catalogues";
import type { Day } from "../rules/days";
import { type LiftMaxView, sessionMaxesOfAll } from "../rules/session-maxes";
import type { Database } from "../storage/database";
import { allMovements, allRecords } from "./shared";

/** The 1RM of every lift that has one on that day, by its id. Without a day, none is read. */
export async function readLiftMaxes(data: Database, day: Day | null): Promise<Readonly<Record<string, LiftMaxView>>> {
  if (day === null) return {};
  const lifts = [...(await allMovements(data)).values()].filter((movement) => movement.isLift);
  return sessionMaxesOfAll({ records: await allRecords(data), lifts, catalogue: catalogues.movements }, day);
}
