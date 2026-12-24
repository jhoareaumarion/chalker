import { androidSqlite } from "../../src/storage/android";
import { COPY, NAME } from "../../src/storage/open";
import type { Sqlite } from "../../src/storage/sqlite";

// In place of node.ts on a phone: the plugin itself, on databases that are not those of the app.

const named = (name: string) => `test-${name}`;

const sqlite: Sqlite = {
  open: (name) => androidSqlite.open(named(name)),
  remove: (name) => androidSqlite.remove(named(name)),
};

export async function newSqlite(): Promise<Sqlite> {
  await sqlite.remove(NAME);
  await sqlite.remove(COPY);
  return sqlite;
}
