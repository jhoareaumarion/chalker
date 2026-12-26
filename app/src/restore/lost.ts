import { draftKind } from "../data/sessionDrafts";
import type { Entries } from "../site-copy/check";
import type { Database } from "../storage/database";
import { sessionDrafts } from "../storage/tables";
import { pressesOf, rowsEntered, settingsOf } from "../switch/compare";

/** What an athlete sees of a logbook to tell it from another one. */
export interface Summary {
  readonly sessions: number;
  /** The day of the last session that was done; null without one. */
  readonly last: string | null;
}

export async function summaryOf(data: Database): Promise<Summary> {
  const [row] = await data.query(
    "select count(*) as n, max(case when is_planned = 0 then performed_on end) as last from sessions",
  );
  return { sessions: Number(row?.n), last: row?.last == null ? null : String(row.last) };
}

/** The rows of a table, by id, with the time of what the athlete last did to each. */
async function rowsOf(data: Database, table: string, column: string, where = "true") {
  const rows = await data.query(`select id, ${column} as at from ${table} where ${where}`);
  return new Map(rows.map(({ id, at }) => [String(id), String(at)]));
}

export interface Lost extends Entries {
  /** Nights, workouts or weights that came from other applications. */
  readonly received: boolean;
}

/** What is on this phone and not in the backup, in its last state: restoring erases it. Each row counts once. */
export async function lostBy(here: Database, backup: Database): Promise<Lost> {
  const missing = async (table: string, column: string, where?: string) => {
    const there = await rowsOf(backup, table, column, where);
    const absent = new Set<string>();
    let corrected = 0;
    for (const [id, at] of await rowsOf(here, table, column, where)) {
      const former = there.get(id);
      if (former === undefined) absent.add(id);
      else if (at > former) corrected++;
    }
    return { absent, corrected };
  };
  const sessions = await missing("sessions", "updated_at");
  // Those of a session that goes are counted with it.
  const records = await missing("rep_max_records", "updated_at");
  const ofSessions = await here.query("select id, session_id from rep_max_records where session_id is not null");
  const withTheirs = ofSessions.filter(
    ({ id, session_id }) => records.absent.has(String(id)) && sessions.absent.has(String(session_id)),
  );
  const skills = await missing("skill_achievements", "updated_at");
  const weights = await missing("body_weights", "updated_at", "source is null");
  const movements = await missing("movements", "created_at", "created_by_athlete_id is not null");
  const kept = await rowsEntered(backup, "pr_attempt_dismissals");
  const aside = [...(await rowsEntered(here, "pr_attempt_dismissals")).values()].filter(
    ({ key, at }) => at > (kept.get(key)?.at ?? ""),
  );
  // The settings of a logbook that has nothing to do with the backup are no entry.
  const related = sessions.absent.size < (await here.count("sessions"));
  const settings = related && (await settingsOf(here)) !== (await settingsOf(backup));

  const received = [
    await missing("workouts", "changed_at"),
    await missing("nights", "changed_at"),
    await missing("wearable_records", "changed_at"),
    await missing("body_weights", "changed_at", "source is not null"),
  ].some(({ absent }) => absent.size > 0);

  const typed = new Map((await backup.all(sessionDrafts)).map(({ id, content }) => [id, content]));
  const drafts = (await here.all(sessionDrafts)).filter(({ id, content }) => typed.get(id) !== content);
  const others = [skills, weights, movements].reduce(
    (sum, { absent, corrected }) => sum + absent.size + corrected,
    pressesOf(aside),
  );
  return {
    sessions: sessions.absent.size,
    others:
      others + sessions.corrected + records.absent.size + records.corrected - withTheirs.length + Number(settings),
    drafts: drafts.filter(({ id }) => draftKind(id) === "typed").length,
    run: drafts.some(({ id }) => draftKind(id) === "run"),
    received,
  };
}
