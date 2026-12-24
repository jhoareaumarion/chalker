import type { Database } from "./database";

/** One row when something of the athlete's is there, without reading what it is. */
const anything = {
  read: (query: (sql: string, values: readonly never[]) => Promise<readonly unknown[]>) =>
    query(
      ["athletes", "sessions", "rep_max_records", "skill_achievements", "body_weights", "session_drafts"]
        .map((table) => `select 1 as found where exists (select 1 from ${table})`)
        .join(" union all "),
      [],
    ),
};

/**
 * Whether this is a logbook: begun, copied from the site or restored, it has its settings. One that was used before the
 * app had a first arrival may have none, and still holds sessions, records or skills.
 */
export const isBegun = async (data: Database): Promise<boolean> => (await data.all(anything)).length > 0;
