import { androidSqlite } from "../storage/android";
import { Database } from "../storage/database";
import { migrations as published } from "../storage/migrations/migrations";
import {
  COPY,
  DamagedDatabaseError,
  freePath,
  IMPORTED,
  isSoundCopy,
  NewerDatabaseError,
  openRestored,
  RESTORED,
  SNAPSHOT,
} from "../storage/open";
import type { Sqlite } from "../storage/sqlite";
import { database } from "../storage/storage";
import { phone } from "./phone";
import type { RecoveryKey } from "./recovery-key";

/** A backup on the phone, with what the homelab asks for beside it (docs/reference/configuration.md). */
export interface BackupFile {
  readonly path: string;
  readonly size: number;
  readonly sha256: string;
  readonly format: number;
}

/** In place of a key: that of this phone, which the page is not given. */
export const KEPT = Symbol("The key of this phone");

export type OpenOptions = { path: string; newest: number; into: string } & (
  | { key: string }
  /** With the key of this phone: refused with "no-key" when it has none. */
  | { kept: true }
);

export type MakeOptions = { database: string } & (
  | { key: string }
  /** With the key of this phone, for a file that the athlete keeps: refused when it has none. */
  | { kept: true }
);

/** The Android side, Backup.java: the file itself, whose format is in docs/reference/backup-file.md. */
export interface BackupFiles {
  make(options: MakeOptions): Promise<BackupFile>;
  /** `newest`: the last version of the database that is understood. `into`: where to write it. */
  open(options: OpenOptions): Promise<unknown>;
  /** Deletes the backup on the phone, and one that was left unfinished. */
  remove(): Promise<unknown>;
}

const problems = ["not-a-backup", "newer", "damaged", "wrong-key"] as const;

/** Why a backup was not opened: another file, one of a later version of the app, one that was damaged or cut, or the key. */
export class BackupError extends Error {
  readonly problem: (typeof problems)[number];

  constructor(problem: (typeof problems)[number]) {
    super(`The backup was not opened: ${problem}`);
    this.problem = problem;
  }
}

export class Backups {
  readonly #sqlite: Sqlite;
  readonly #files: BackupFiles;
  readonly #data: () => Promise<Database>;
  readonly #migrations: readonly (readonly string[])[];
  #last: Promise<unknown> = Promise.resolve();

  constructor(sqlite: Sqlite, files: BackupFiles, data: () => Promise<Database>, migrations = published) {
    this.#sqlite = sqlite;
    this.#files = files;
    this.#data = data;
    this.#migrations = migrations;
  }

  /**
   * Makes the backup of the data as it is now, in place of the former file. A change made meanwhile waits for the copy
   * of the database, not for the rest, and is not in it.
   */
  make(key: RecoveryKey | typeof KEPT): Promise<BackupFile> {
    return this.#inTurn(async () => {
      const data = await this.#data();
      const path = await freePath(this.#sqlite, SNAPSHOT);
      try {
        await data.copyTo(path);
        // Sent, a damaged one would take the place of a good one.
        if (!(await isSoundCopy(this.#sqlite, SNAPSHOT))) throw new DamagedDatabaseError();
        return await this.#files.make({ database: path, ...(key === KEPT ? { kept: true } : { key }) });
      } finally {
        await this.#sqlite.remove(SNAPSHOT);
      }
    });
  }

  /**
   * The data of a backup, checked and brought to the newest version, in a database of its own, `RESTORED`: the one in
   * use, and its copy from before a migration, are not touched. Its movements are those of the seed it was made with.
   * Close it, then `discard` it once it is of no more use. Throws a BackupError, and then nothing is left of it.
   */
  open(path: string, key: RecoveryKey | typeof KEPT): Promise<Database> {
    return this.#inTurn(async () => {
      const into = await freePath(this.#sqlite, RESTORED);
      try {
        await this.#files.open({
          path,
          newest: this.#migrations.length,
          into,
          ...(key === KEPT ? { kept: true } : { key }),
        });
        return new Database(await openRestored(this.#sqlite, this.#migrations));
      } catch (error) {
        throw backupError(error);
      }
    });
  }

  /** Deletes what `open` made. */
  discard(): Promise<void> {
    return this.#inTurn(() => this.#sqlite.remove(RESTORED));
  }

  /**
   * Deletes every copy of the data that is on the phone besides the database in use, for erasing everything (#1112).
   * The one from before a migration first: an empty database is filled again from it (storage/open.ts).
   */
  eraseCopies(): Promise<void> {
    return this.#inTurn(async () => {
      await this.#sqlite.remove(COPY);
      await this.#sqlite.remove(SNAPSHOT);
      await this.#sqlite.remove(RESTORED);
      await this.#sqlite.remove(IMPORTED);
      await this.#files.remove();
    });
  }

  /** Two at once would share the same databases. */
  #inTurn<T>(work: () => Promise<T>): Promise<T> {
    const done = this.#last.then(work);
    this.#last = done.catch(() => {});
    return done;
  }
}

function backupError(error: unknown): unknown {
  if (error instanceof NewerDatabaseError) return new BackupError("newer");
  if (error instanceof DamagedDatabaseError) return new BackupError("damaged");
  const problem = problems.find((one) => one === (error as { code?: unknown }).code);
  return problem ? new BackupError(problem) : error;
}

/** Those of the athlete: `await backups.make(key)`, `await backups.open(path, key)`. */
export const backups = new Backups(androidSqlite, phone, database);
