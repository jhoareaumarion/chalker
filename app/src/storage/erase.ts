import type { Change } from "./database";
import { statement } from "./sqlite";

// What erasing everything (#1112) does to each table of the migrations. A table that a later migration adds has to be
// named here: tests/storage/erase.test.ts fails on one that is not.

/** Emptied, in this order: a row goes before the one it names. */
const emptied = [
  "part_movement_quantities",
  "part_movements",
  "strength_sets",
  "planned_sets",
  "rep_max_records",
  "pr_attempt_dismissals",
  "workouts",
  "nights",
  "wearable_records",
  "session_parts",
  "sessions",
  "session_drafts",
  "skill_achievements",
  "body_weights",
  "athletes",
] as const;

export const erasedTables: readonly string[] = [...emptied, "movements", "deletions"];

export const erasure: Change = [
  ...emptied.map((table) => statement(`delete from ${table}`)),
  // The movements the athlete added. The others are the catalogue, which is not theirs.
  statement("delete from movements where created_by_athlete_id is not null"),
  // Last: each row deleted above has left a mark in it.
  statement("delete from deletions"),
];
