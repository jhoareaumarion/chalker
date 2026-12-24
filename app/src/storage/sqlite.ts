// What the storage asks of SQLite: the plugin on a phone (android.ts), Node in the tests (tests/storage/node.ts).

/** What a column holds. Truths are 0 and 1, decimals are texts, lists are JSON: see tables.ts. */
export type Value = string | number | null;

export type Row = Readonly<Record<string, Value>>;

export interface Statement {
  readonly sql: string;
  readonly values: readonly Value[];
}

export const statement = (sql: string, ...values: readonly Value[]): Statement => ({ sql, values });

export interface SqliteFile {
  /** Where it is, for `attach` and `vacuum into`. */
  readonly path: string;
  query(sql: string, values?: readonly Value[]): Promise<readonly Row[]>;
  /** One transaction: all the statements, or nothing. */
  run(statements: readonly Statement[]): Promise<void>;
  /** For the few statements that SQLite refuses inside a transaction. */
  runAlone(statement: Statement): Promise<void>;
  close(): Promise<void>;
}

export interface Sqlite {
  /** Opens a database, empty and at version 0 when it does not exist. Foreign keys are checked. */
  open(name: string): Promise<SqliteFile>;
  /** Deletes a database, if it exists. It is closed first. */
  remove(name: string): Promise<void>;
}
