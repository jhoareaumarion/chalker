import type { Change } from "./database";
import { statement } from "./sqlite";

// What erasing everything (#1112) does to each table of the migrations. A table that a later migration adds has to be
// named here: tests/storage/erase.test.ts fails on one that is not.

/** What goes, table by table, in this order: a row goes before the one it names. All the rows, or those of `where`. */
export const erasedRows: readonly { readonly table: string; readonly where?: string }[] = [
  { table: "part_movement_quantities" },
  { table: "part_movements" },
  { table: "strength_sets" },
  { table: "planned_sets" },
  { table: "rep_max_records" },
  { table: "pr_attempt_dismissals" },
  { table: "workouts" },
  { table: "nights" },
  { table: "wearable_records" },
  { table: "session_feelings" },
  { table: "session_parts" },
  { table: "sessions" },
  { table: "session_drafts" },
  { table: "skill_achievements" },
  { table: "body_weights" },
  { table: "site_copies" },
  { table: "site_switches" },
  { table: "brand_readings" },
  { table: "bookings" },
  { table: "athletes" },
  // The movements the athlete added. The others are the catalogue, which is not theirs.
  { table: "movements", where: "created_by_athlete_id is not null" },
  // Last: each row deleted above has left a mark in it.
  { table: "deletions" },
];

export const erasure: Change = erasedRows.map(({ table, where }) =>
  statement(`delete from ${table}${where ? ` where ${where}` : ""}`),
);
