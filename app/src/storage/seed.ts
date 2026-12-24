import { type Movement, movementKeyOf } from "../rules/movement";
import type { MovementAliases } from "../rules/movement-aliases";
import type { MovementCatalogue } from "../rules/movement-catalogue";
import { movementSeedApply } from "../rules/movement-seed";
import { compareText } from "../rules/strings";
import { seededMovementId } from "./ids";
import { type SqliteFile, type Statement, statement } from "./sqlite";
import { dismissals, movements } from "./tables";

// The statements that bring the movements of the database up to the seed: `Database.addSeed` runs them.

/** The tables whose `movement_id` names a movement. `sessions.planned_lifts` does too, in JSON. */
export const MOVEMENT_TABLES = [
  "strength_sets",
  "part_movements",
  "planned_sets",
  "rep_max_records",
  "pr_attempt_dismissals",
] as const;

/** None when nothing changes. */
export async function seedStatements(
  file: SqliteFile,
  catalogue: MovementCatalogue,
  aliases: MovementAliases,
  now: string,
): Promise<readonly Statement[]> {
  const known = await movements.read((sql, values) => file.query(sql, values), "true", []);
  const { changed, merged, missing } = movementSeedApply(known, catalogue, aliases, now);
  const ids = new Set(known.map((m) => m.id));
  const added: Movement[] = [];
  for (const { name, isLift } of missing) {
    const nameKey = movementKeyOf(name);
    let id = await seededMovementId(nameKey);
    // Taken by a movement of a former seed, renamed since, whose name is now that of another one.
    for (let n = 2; ids.has(id); n++) id = await seededMovementId(`${nameKey}#${n}`);
    ids.add(id);
    added.push({
      id,
      name,
      nameKey,
      isLift,
      createdByAthleteId: null,
      createdAt: now,
      completedAt: null,
      completionNotifiedAt: null,
      completionSeenAt: null,
    });
  }
  // What names a lost movement moves before it goes, and a name is taken once those that had it are gone.
  return [
    ...(merged.length > 0 ? await mergeStatements(file, merged) : []),
    ...[...changed, ...added].flatMap((movement) => movements.save(movement)),
  ];
}

async function mergeStatements(
  file: SqliteFile,
  merged: readonly { readonly from: string; readonly into: string }[],
): Promise<readonly Statement[]> {
  const into = new Map(merged.map((m) => [m.from, m.into]));
  const final = (id: string) => into.get(id) ?? id;

  // One dismissal for a lift and a count of reps: the latest, or else the one of the movement that stays.
  const all = await dismissals.read((sql, values) => file.query(sql, values), "true", []);
  const latest = all.toSorted(
    (a, b) => compareText(b.createdAt, a.createdAt) || Number(into.has(a.movementId)) - Number(into.has(b.movementId)),
  );
  const seen = new Set<string>();
  const beaten = latest.filter(({ movementId, reps }) => {
    const key = `${final(movementId)} ${reps}`;
    return seen.size === seen.add(key).size;
  });

  const planned = await file.query("select id, planned_lifts from sessions where planned_lifts <> '[]'");
  const lifts = planned.flatMap(({ id, planned_lifts }) => {
    const former: string[] = JSON.parse(String(planned_lifts));
    if (!former.some((lift) => into.has(lift))) return [];
    const replaced = JSON.stringify([...new Set(former.map(final))]);
    return [statement("update sessions set planned_lifts = ? where id = ?", replaced, String(id))];
  });

  return [
    ...beaten.flatMap(({ id }) => dismissals.remove(id)),
    ...merged.flatMap((m) =>
      MOVEMENT_TABLES.map((table) =>
        statement(`update ${table} set movement_id = ? where movement_id = ?`, m.into, m.from),
      ),
    ),
    ...lifts,
    ...merged.flatMap((m) => movements.remove(m.from)),
  ];
}
