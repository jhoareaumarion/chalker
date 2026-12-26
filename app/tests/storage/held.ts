import { followedTables } from "../../src/storage/changes";
import { NAME } from "../../src/storage/open";
import type { Sqlite, SqliteFile } from "../../src/storage/sqlite";

/** The version, the schema and every row. */
export async function everything(file: SqliteFile) {
  const rows: Record<string, unknown> = {};
  for (const table of [...followedTables, "site_copies", "brand_readings", "bookings", "deletions"]) {
    rows[table] = await file.query(`select * from ${table} order by rowid`);
  }
  return {
    version: await file.query("pragma user_version"),
    schema: await file.query("select type, name, sql from sqlite_schema where sql is not null order by type, name"),
    rows,
  };
}

/** What a database holds, opened as it is. */
export async function held(sqlite: Sqlite, name = NAME) {
  const file = await sqlite.open(name);
  const all = await everything(file);
  await file.close();
  return all;
}
