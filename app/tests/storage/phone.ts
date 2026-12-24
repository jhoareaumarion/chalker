import { androidSqlite } from "../../src/storage/android";
import { COPY, IMPORTED, NAME, RESTORED, SNAPSHOT } from "../../src/storage/open";
import type { Sqlite } from "../../src/storage/sqlite";

// In place of node.ts on a phone: the plugin itself, on databases that are not those of the app.

const named = (name: string) => `test-${name}`;

const sqlite: Sqlite = {
  open: (name) => androidSqlite.open(named(name)),
  remove: (name) => androidSqlite.remove(named(name)),
};

export async function newSqlite(): Promise<Sqlite> {
  for (const name of [NAME, COPY, SNAPSHOT, RESTORED, IMPORTED]) await sqlite.remove(name);
  return sqlite;
}
