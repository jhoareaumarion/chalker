import type { Database } from "../storage/database";
import type { CopyDifference, LeftOut } from "../storage/tables";
import { deletionsOf, enteredTables, rowsEntered } from "./compare";

// The second check, when the logbook of this phone is kept (#1139): the copy of the site was found whole by
// site-copy/check.ts, and now all that it holds has to be here too, or known to be left out.

const AREAS = {
  sessions: "sessions",
  rep_max_records: "records",
  skill_achievements: "skills",
  body_weights: "weights",
  pr_attempt_dismissals: "dismissals",
  movements: "content",
} as const;

/** What a row says, for those that have the same date on both sides: loads as texts, which are exact. */
const CONTENTS = {
  sessions: `select id, performed_on || ' ' || performed_at || ' ' || is_planned
      || ' ' || (select coalesce(group_concat(type, ','), '') from (
        select type from session_parts p where p.session_id = s.id order by p.position))
      || ' ' || (select coalesce(group_concat(one, ','), '') from (
        select t.reps || 'x' || coalesce(t.load_kg, '') as one from strength_sets t join session_parts p on p.id = t.part_id
        where p.session_id = s.id order by p.position, t.position))
      || ' ' || (select coalesce(group_concat(one, ','), '') from (
        select coalesce(m.reps, '') || ':' || (select coalesce(group_concat(one, '+'), '') from (
          select q.value || q.unit as one from part_movement_quantities q where q.part_movement_id = m.id order by one
        )) as one from part_movements m join session_parts p on p.id = m.part_id
        where p.session_id = s.id order by p.position, m.position, m.set_position))
      || ' ' || (select coalesce(group_concat(one, ','), '') from (
        select coalesce(n.reps, '') || 'x' || coalesce(n.load_kg, '') as one from planned_sets n
        where n.session_id = s.id order by n.position)) as said from sessions s`,
  rep_max_records: "select id, reps || 'x' || load_kg || ' ' || performed_on as said from rep_max_records",
  skill_achievements: "select id, skill_key || ' ' || level as said from skill_achievements",
  body_weights: "select id, weight_kg || ' ' || measured_on as said from body_weights where source is null",
} as const;

const contents = async (database: Database, table: keyof typeof CONTENTS) =>
  new Map((await database.query(CONTENTS[table])).map(({ id, said }) => [String(id), String(said)]));

/**
 * What the site has and this logbook has not, nor deleted, nor left out; none when nothing is lost. Counted: `site` is
 * what is there, `here` how many of them are here or accounted for.
 */
export async function missingHere(
  phone: Database,
  site: Database,
  leftOut: readonly LeftOut[],
): Promise<readonly CopyDifference[]> {
  const deletions = await deletionsOf(phone);
  const left = new Set(leftOut.map(({ table, id, at }) => `${table} ${id} ${at}`));
  const differences: CopyDifference[] = [];
  const add = (area: CopyDifference["area"], all: number, missing: number) => {
    if (missing > 0)
      differences.push({ area, site: String(all), here: String(all - missing), unit: null, missing: [], changed: [] });
  };
  for (const table of enteredTables) {
    const [there, here] = [await rowsEntered(site, table), await rowsEntered(phone, table)];
    const same = table in CONTENTS ? (table as keyof typeof CONTENTS) : null;
    const [saidThere, saidHere] = same ? [await contents(site, same), await contents(phone, same)] : [null, null];
    let missing = 0;
    for (const row of there.values()) {
      if (left.has(`${table} ${row.id} ${row.at}`)) continue;
      const one = here.get(row.key);
      if (!one) {
        // One that the catalogue has here is no longer the athlete's own, but it is there.
        const known =
          table === "movements" &&
          (await phone.query("select 1 from movements where name_key = ?", row.key)).length > 0;
        if (!known && !deletions.has(`${table} ${row.id}`)) missing++;
      } else if (one.at < row.at) missing++;
      else if (one.at === row.at && saidThere && saidThere.get(row.id) !== saidHere?.get(one.id)) missing++;
    }
    add(AREAS[table], there.size, missing);
  }
  return differences;
}
