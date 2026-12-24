import { registerPlugin } from "@capacitor/core";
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
import type { RecoveryKey } from "./recovery-key";

/** A backup on the phone, with what the homelab asks for beside it (docs/reference/configuration.md). */
export interface BackupFile {
  readonly path: string;
  readonly size: number;
  readonly sha256: string;
  readonly format: number;
}

/** The Android side, Backup.java: the file itself, whose format is in docs/reference/backup-file.md. */
export interface BackupFiles {
  make(options: { database: string; key: string }): Promise<BackupFile>;
  /** `newest`: the last version of the database that is understood. `into`: where to write it. */
  open(options: { path: string; key: string; newest: number; into: string }): Promise<unknown>;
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
  make(key: RecoveryKey): Promise<BackupFile> {
    return this.#inTurn(async () => {
      const data = await this.#data();
      const path = await freePath(this.#sqlite, SNAPSHOT);
      try {
        await data.copyTo(path);
        // Sent, a damaged one would take the place of a good one.
        if (!(await isSoundCopy(this.#sqlite, SNAPSHOT))) throw new DamagedDatabaseError();
        return await this.#files.make({ database: path, key });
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
  open(path: string, key: RecoveryKey): Promise<Database> {
    return this.#inTurn(async () => {
      const into = await freePath(this.#sqlite, RESTORED);
      try {
        await this.#files.open({ path, key, newest: this.#migrations.length, into });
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

/** In a browser, `npm run dev` alone, there is no file of a backup to delete. */
const files = registerPlugin<BackupFiles>("Backup", { web: { remove: async () => {} } });

/** Those of the athlete: `await backups.make(key)`, `await backups.open(path, key)`. */
export const backups = new Backups(androidSqlite, files, database);
