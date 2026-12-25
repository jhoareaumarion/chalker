/**
 * The tables whose changes are kept, to synchronise several devices later (ADR 0066, section 8): each row has the time
 * it was last changed, `changed_at`, and a deleted one leaves a mark in `deletions`. The database does it itself, so that
 * no writer can forget it, and so that it also holds for what a deletion does to other rows. Nothing reads it yet.
 */
export const followedTables = [
  "athletes",
  "movements",
  "sessions",
  "session_parts",
  "strength_sets",
  "part_movements",
  "part_movement_quantities",
  "planned_sets",
  "rep_max_records",
  "pr_attempt_dismissals",
  "skill_achievements",
  "body_weights",
  "wearable_records",
  "workouts",
  "nights",
  "session_feelings",
] as const;

const now = "strftime('%Y-%m-%dT%H:%M:%fZ', 'now')";

/** An insertion takes its time from the default of the column. */
export const triggers: readonly string[] = followedTables.flatMap((table) => [
  // A row that says another time itself keeps it: one that comes from another device.
  `create trigger ${table}_changed after update on ${table} when new.changed_at = old.changed_at begin
  update ${table} set changed_at = ${now} where id = new.id;
end`,
  `create trigger ${table}_deleted after delete on ${table} begin
  insert or replace into deletions (table_name, row_id, deleted_at) values ('${table}', old.id, ${now});
end`,
  `create trigger ${table}_inserted after insert on ${table} begin
  delete from deletions where table_name = '${table}' and row_id = new.id;
end`,
]);
