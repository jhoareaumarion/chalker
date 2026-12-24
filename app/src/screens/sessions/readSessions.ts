import { catalogues } from "../../catalogues";
import { allMovements, allRecords, shared, theAthlete } from "../../data/shared";
import type { Day } from "../../rules/days";
import type { CalendarSession } from "../../rules/session-calendar";
import { type SessionRow, sessionListOpened, sessionRowsOf } from "../../rules/session-rows";
import type { Database } from "../../storage/database";
import { type Kind, sessions, workouts } from "../../storage/tables";

// What the list of the sessions reads: a few columns of all of them for the calendar, and whole the ones that it shows.

const having = (...types: readonly string[]) =>
  `exists (select 1 from session_parts where session_id = sessions.id and type in (${types.map((t) => `'${t}'`).join(", ")}))`;

/** The marks of the calendar, in the order of the list. */
const marks: Pick<Kind<CalendarSession>, "read"> = {
  async read(query, where, values) {
    const rows = await query(
      `select id, performed_on, is_planned, ${having("amrap", "for_time", "emom")} as wod,
        ${having("strength")} as strength, ${having("accessory")} as renfo
        from sessions where ${where} order by performed_on desc, performed_at desc, created_at desc, id desc`,
      values,
    );
    return rows.map((row) => ({
      id: String(row.id),
      performedOn: String(row.performed_on),
      planned: row.is_planned === 1,
      wod: row.wod === 1,
      strength: row.strength === 1,
      renfo: row.renfo === 1,
    }));
  },
};

export const allMarks = shared((data) => data.all(marks));

/** The cards already worked out: the next ones are added to them, until the data changes. */
const theRows = shared(async (_: Database): Promise<Map<string, SessionRow>> => new Map());

export const idsIn = "in (select value from json_each(?))";

/** Rows of whole sessions, with all that their cards say. */
export async function rowsOf(data: Database, where: string, given: string): Promise<readonly SessionRow[]> {
  const those = await data.all(sessions, where, given);
  const linked = await data.all(workouts, `session_id ${idsIn}`, JSON.stringify(those.map(({ id }) => id)));
  return sessionRowsOf(those, {
    movements: await allMovements(data),
    records: await allRecords(data),
    catalogue: catalogues.movements,
    benchmarks: catalogues.benchmarks,
    sex: (await theAthlete(data)).sex,
    workouts: linked,
  });
}

/** `asked` is how many sessions to show at least: more than those the list opens with once the athlete goes further. */
export async function readSessions(data: Database, today: Day, asked: number) {
  const all = await allMarks(data);
  const opened = sessionListOpened(
    all.map(({ performedOn }) => performedOn),
    today,
  );
  const shown = all.slice(0, Math.max(opened, asked));
  const rows = await theRows(data);
  const missing = shown.filter(({ id }) => !rows.has(id)).map(({ id }) => id);
  if (missing.length > 0) {
    for (const row of await rowsOf(data, `id ${idsIn}`, JSON.stringify(missing))) rows.set(row.session.id, row);
  }
  return {
    today,
    all,
    rows: shown.flatMap(({ id }) => rows.get(id) ?? []),
    movements: await allMovements(data),
  };
}

export type SessionsRead = Awaited<ReturnType<typeof readSessions>>;
