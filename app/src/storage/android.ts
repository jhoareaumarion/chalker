import { registerPlugin } from "@capacitor/core";
import { CapacitorSQLite } from "@capacitor-community/sqlite";
import type { Sqlite, SqliteFile, Statement } from "./sqlite";

// SQLite on the phone, by the plugin. Of the plugin, only what is below is used:
// - not its own upgrades: they copy the file while it is open, delete the copy, and open a newer database as if it were
//   not one (open.ts);
// - `executeSet` rather than `execute`, which cuts a text into statements and gets triggers and comments wrong;
// - not its `deleteDatabase`, which opens the file first, and so keeps a damaged one for ever (DatabaseFile.java);
// - no transaction over several calls: a failure in between would leave it open.
// No column may be called last_modified or sql_deleted: the plugin would then turn deletions into updates.

const databaseFile = registerPlugin<{ remove(options: { database: string }): Promise<void> }>("DatabaseFile");

/** A connection outlives the page, which Android may load again. */
async function connect(database: string) {
  await disconnect(database).catch(() => {}); // there was none
  await CapacitorSQLite.createConnection({
    database,
    version: 1, // for the upgrades of the plugin
    encrypted: false,
    mode: "no-encryption",
    readonly: false,
  });
}

const disconnect = (database: string) => CapacitorSQLite.closeConnection({ database, readonly: false });

export const androidSqlite: Sqlite = {
  async open(database): Promise<SqliteFile> {
    await connect(database);
    await CapacitorSQLite.open({ database, readonly: false });
    const { url } = await CapacitorSQLite.getUrl({ database, readonly: false });
    if (!url) throw new Error("The database has no address");
    const run = async (statements: readonly Statement[], transaction: boolean) => {
      if (statements.length === 0) return; // refused by the plugin
      const set = statements.map(({ sql, values }) => ({ statement: sql, values: [...values] }));
      await CapacitorSQLite.executeSet({ database, set, transaction, readonly: false, returnMode: "no" });
    };
    return {
      path: url.replace(/^file:\/\//, ""),
      query: async (sql, values = []) =>
        (await CapacitorSQLite.query({ database, statement: sql, values: [...values], readonly: false })).values ?? [],
      run: (statements) => run(statements, true),
      runAlone: (statement) => run([statement], false),
      close: () => disconnect(database),
    };
  },
  async remove(database) {
    await disconnect(database).catch(() => {}); // there was none
    await databaseFile.remove({ database });
  },
};
