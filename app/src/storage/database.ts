import { type Athlete, newAthlete } from "../rules/athlete";
import type { Movements } from "../rules/movement";
import type { MovementAliases } from "../rules/movement-aliases";
import type { MovementCatalogue } from "../rules/movement-catalogue";
import { type Store, store } from "../store";
import { putInPlace } from "./open";
import { seedStatements } from "./seed";
import { type Row, type Sqlite, type SqliteFile, type Statement, statement, type Value } from "./sqlite";
import { athletes, type Kind, movements } from "./tables";

/** What a change does, made by `save` and `remove`. */
export type Change = readonly Statement[];

export const save = <T>(kind: Kind<T>, value: T): Change => kind.save(value);

export const remove = <T>(kind: Kind<T>, id: string): Change => kind.remove(id);

/** `Database.all`, for `Database.changeIn`. */
export type Read = <T>(
  kind: Pick<Kind<T>, "read">,
  where: string,
  ...values: readonly Value[]
) => Promise<readonly T[]>;

/** Which logbook the data is, compared by identity: the one that was there at the opening, or put in place since. */
export interface Logbook {
  /** The database aside that it came from, `IMPORTED` or `RESTORED`; null for the first one. */
  readonly from: string | null;
}

/**
 * The data of the athlete. The kinds are those of tables.ts:
 *
 *   const plans = await database.all(sessions, "is_planned = 1 and performed_on >= ?", today);
 *   await database.write(save(sessions, done), save(records, record), save(workouts, linked));
 */
export class Database {
  readonly #logbook = store<Logbook>({ from: null });

  /** Moves when the logbook is replaced by another one: what was open of the former one closes (src/logbook.ts). */
  readonly logbook: Pick<Store<Logbook>, "get" | "subscribe"> = this.#logbook;

  readonly #file: SqliteFile;
  #last: Promise<unknown> = Promise.resolve();
  readonly #changes = store(0);

  /** How many times the data changed since the app opened: a page reads again when it moves (src/data/useData.ts). */
  readonly changes: Pick<Store<number>, "get" | "subscribe"> = this.#changes;

  constructor(file: SqliteFile) {
    this.#file = file;
  }

  /**
   * Those for which `where` is true, SQL on the columns of the table, or all, in the order of the kind. A kind that is
   * only read will do: a list over all the years takes what it shows, not whole sessions.
   */
  all<T>(kind: Pick<Kind<T>, "read">, where = "true", ...values: readonly Value[]): Promise<readonly T[]> {
    return this.#inTurn(() => kind.read((sql, given) => this.#file.query(sql, given), where, values));
  }

  async find<T>(kind: Kind<T>, id: string): Promise<T | null> {
    return (await this.all(kind, "id = ?", id))[0] ?? null;
  }

  /** The settings of the athlete, those of a new one until they choose. */
  async athlete(): Promise<Athlete> {
    return (await this.all(athletes))[0] ?? newAthlete();
  }

  /** The movements by id, as the rules take them. */
  async movements(): Promise<Movements> {
    return new Map((await this.all(movements)).map((movement) => [movement.id, movement]));
  }

  /**
   * One transaction: all the changes, or none and an error. They are made in the order given: a session comes before the
   * record or the workout that names it.
   */
  write(...changes: readonly Change[]): Promise<void> {
    return this.#change(() => this.#file.run(changes.flat()));
  }

  /**
   * The same, for what stays open while the athlete works, a run or a form: only in the logbook that it was opened from.
   * False, and nothing is written, when another one was put in place since.
   */
  writeIn(logbook: Logbook, ...changes: readonly Change[]): Promise<boolean> {
    return this.#change(async () => {
      if (this.#logbook.get() !== logbook) return false;
      await this.#file.run(changes.flat());
      return true;
    });
  }

  /** The same, only when nothing changed since `changes` was `seen`: what was worked out from the logbook still holds. */
  writeIf(seen: number, ...changes: readonly Change[]): Promise<boolean> {
    return this.#inTurn(async () => {
      if (this.#changes.get() !== seen) return false;
      await this.#file.run(changes.flat()).finally(() => this.#changes.set(this.#changes.get() + 1));
      return true;
    });
  }

  /**
   * Changes worked out from what the logbook holds: nothing comes between the reading and the writing, neither the hand
   * of the athlete nor another reading. All of them, or none and an error. False in another logbook, as `writeIn`.
   */
  async changeIn(logbook: Logbook, work: (read: Read) => Promise<readonly Change[]>): Promise<boolean> {
    return this.#inTurn(async () => {
      if (this.#logbook.get() !== logbook) return false;
      const read: Read = (kind, where, ...values) =>
        kind.read((sql, given) => this.#file.query(sql, given), where, values);
      const statements = (await work(read)).flat();
      // Nothing to write is no change: no page reads again.
      if (statements.length === 0) return true;
      await this.#file.run(statements).finally(() => this.#changes.set(this.#changes.get() + 1));
      return true;
    });
  }

  /**
   * What is typed of a session, in place of what its draft held: nothing when there is no such draft, or in
   * another logbook. The only write that
   * `changes` does not count, or each key would have the pages read again. A draft is made and taken away by `write`.
   */
  keepDraft(id: string, content: string, logbook: Logbook = this.#logbook.get()): Promise<void> {
    return this.#inTurn(async () => {
      if (this.#logbook.get() !== logbook) return;
      await this.#file.run([statement("update session_drafts set content = ? where id = ?", content, id)]);
    });
  }

  /**
   * Brings the movements up to the seed of this version of the app (movement-seed.ts), in one transaction. Nothing is
   * written when nothing changes.
   */
  addSeed(catalogue: MovementCatalogue, aliases: MovementAliases, now: string): Promise<void> {
    return this.#change(async () => {
      const statements = await seedStatements(this.#file, catalogue, aliases, now);
      if (statements.length > 0) await this.#file.run(statements);
    });
  }

  /** How many rows of a table there are, all of them or those of a condition. */
  count(table: string, where = "true"): Promise<number> {
    return this.#inTurn(async () => {
      const [row] = await this.#file.query(`select count(*) as n from ${table} where ${where}`, []);
      return Number(row?.n);
    });
  }

  /**
   * Writes the file again without what was deleted, which SQLite otherwise leaves readable in it: `secure_delete` would
   * not take away what earlier writes left behind.
   */
  compact(): Promise<void> {
    return this.#inTurn(() => this.#file.runAlone(statement("vacuum")));
  }

  /** Writes the whole database in another file, where there is none: as it is between two changes. */
  copyTo(path: string): Promise<void> {
    return this.#inTurn(() => this.#file.runAlone(statement("vacuum into ?", path)));
  }

  /**
   * Puts a database that was made aside, and closed, in place of everything here (open.ts): all, or nothing and an
   * error. This Database goes on with the new data. With `seen`, what `changes` was when the athlete was told what goes:
   * false, and nothing is replaced, when something changed since.
   */
  replaceWith(sqlite: Sqlite, name: string, seen?: number): Promise<boolean> {
    return this.#inTurn(async () => {
      if (seen !== undefined && this.#changes.get() !== seen) return false;
      try {
        await putInPlace(sqlite, this.#file, name);
        this.#logbook.set({ from: name });
      } finally {
        this.#changes.set(this.#changes.get() + 1);
      }
      return true;
    });
  }

  /** Figures that no kind gives, a count or a sum, asked in SQL. */
  query(sql: string, ...values: readonly Value[]): Promise<readonly Row[]> {
    return this.#inTurn(() => this.#file.query(sql, values));
  }

  close(): Promise<void> {
    return this.#inTurn(() => this.#file.close());
  }

  /**
   * All that changes what the database holds goes through here. The number moves before the next query, so that a reading
   * cut by a change always sees it; also after an error, which may come once the change is made.
   */
  #change<T>(work: () => Promise<T>): Promise<T> {
    return this.#inTurn(() => work().finally(() => this.#changes.set(this.#changes.get() + 1)));
  }

  /** A session is read by several queries: no change may come between two of them. */
  #inTurn<T>(work: () => Promise<T>): Promise<T> {
    const done = this.#last.then(work);
    this.#last = done.catch(() => {});
    return done;
  }
}
