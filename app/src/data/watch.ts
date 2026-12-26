import type { Database } from "../storage/database";
import { nights, workouts } from "../storage/tables";

/** A watch app is known by what it gave: a night or a workout, however old. */
export const watchGave = async (data: Database): Promise<boolean> =>
  (await data.all(nights, "id in (select id from nights limit 1)")).length > 0 ||
  (await data.all(workouts, "id in (select id from workouts limit 1)")).length > 0;
