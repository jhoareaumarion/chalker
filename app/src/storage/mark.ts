import { followedTables } from "./changes";

/** The movements of the seed change with the app, and are nothing of the athlete's. */
const theirs: Partial<Record<(typeof followedTables)[number], string>> = {
  movements: "where created_by_athlete_id is not null",
};

const milliseconds = (column: string) => `cast(unixepoch(${column}, 'subsec') * 1000 as integer)`;
const seen = (table: string, column: string, where = "") =>
  `(select count(*) || ':' || coalesce(sum(${milliseconds(column)}), 0) from ${table} ${where})`;

/**
 * One text that says what the logbook holds: another one after any change of the athlete's, and null when there is no
 * logbook. It is not compared as a time, so it does not matter that the clock of the phone was wrong or went back. The
 * worker asks it with the page closed, to know whether the last backup has everything (Backups.java).
 */
export const mark = `select case when exists (select 1 from athletes) then ${[
  ...followedTables.map((table) => seen(table, "changed_at", theirs[table])),
  seen("deletions", "deleted_at"),
  // The site deletes its data only once a backup came after the switch: this makes the worker send one by itself.
  "(select coalesce(max(switched_at), '') from site_switches)",
].join(" || ',' || ")} end`;
