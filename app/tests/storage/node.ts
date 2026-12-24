import { mkdtempSync, rmSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { DatabaseSync } from "node:sqlite";
import type { Sqlite, Statement } from "../../src/storage/sqlite";

/** Where a test finds no database yet. On a phone, phone.ts takes the place of this module. */
export const newSqlite = async () => nodeSqlite();

/** SQLite of Node on the files of a folder. */
export function nodeSqlite(folder = mkdtempSync(join(tmpdir(), "chalker-"))): Sqlite {
  const path = (name: string) => join(folder, `${name}.db`);
  return {
    async open(name) {
      const database = new DatabaseSync(path(name));
      database.exec("pragma synchronous = off"); // the disk of a computer is slow, and nothing here is to be kept
      const execute = (statements: readonly Statement[]) => {
        for (const { sql, values } of statements) database.prepare(sql).run(...values);
      };
      return {
        path: path(name),
        query: async (sql, values = []) => database.prepare(sql).all(...values) as Record<string, string>[],
        async run(statements) {
          database.exec("begin");
          try {
            execute(statements);
            database.exec("commit");
          } catch (error) {
            if (database.isTransaction) database.exec("rollback");
            throw error;
          }
        },
        runAlone: async (statement) => execute([statement]),
        close: async () => database.close(),
      };
    },
    remove: async (name) => rmSync(path(name), { force: true }),
  };
}
