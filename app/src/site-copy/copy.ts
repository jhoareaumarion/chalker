import type { MovementAliases } from "../rules/movement-aliases";
import type { MovementCatalogue } from "../rules/movement-catalogue";
import type { SkillCatalogue } from "../rules/skill-catalogue";
import { followedTables } from "../storage/changes";
import { type Change, Database, save } from "../storage/database";
import { isFull } from "../storage/full";
import { IMPORTED, openImported } from "../storage/open";
import { type Sqlite, statement } from "../storage/sqlite";
import { type SiteCopy, siteCopies, type WearableRecord, wearableRecords } from "../storage/tables";
import { differencesOf, figuresOf } from "./check";
import { CutError, jsonRows } from "./json-rows";
import {
  athleteHere,
  FORMAT,
  type ListedRecord,
  movementChange,
  movementHere,
  rowsHere,
  type SiteFigures,
  type SiteMovement,
} from "./site-rows";

/**
 * Why there is no copy. "network", "unavailable", "signedOut", "refused" and "noLogbook" are of the connection; "full":
 * the phone; "version": the site no longer speaks to this version; "unreadable": anything else it may have answered.
 */
export type CopyProblem =
  "network" | "unavailable" | "signedOut" | "refused" | "noLogbook" | "full" | "version" | "unreadable";

export class CopyError extends Error {
  readonly problem: CopyProblem;

  constructor(problem: CopyProblem, cause?: unknown) {
    super(`The copy failed: ${problem}`, { cause });
    this.problem = problem;
  }
}

export interface CopySource {
  /** An answer of /api/v1, its bytes as they arrive. Throws a CopyError, before the first byte or in the middle. */
  read(path: string, signal: AbortSignal): AsyncIterable<Uint8Array>;
}

export interface CopyCatalogues {
  readonly movements: MovementCatalogue;
  readonly aliases: MovementAliases;
  readonly skills: SkillCatalogue;
}

/** `total` is an estimate until the end: the site does not announce the size of its answers. */
export type CopyStep = { readonly step: "download"; readonly done: number; readonly total: number } | { step: "check" };

/** A copy that was made, and what the switch says of it to the server; null from a site that does not know the switch. */
export interface MadeCopy extends SiteCopy {
  readonly given: { readonly copy: string; readonly exportedAt: string } | null;
}

/** The rows written at once: more would be held twice in memory, on their way to the database. */
const BATCH = 512 * 1024;

/** How many times the export is asked, when the site reads a watch while its archive is on its way. */
const TRIES = 3;

/**
 * Makes a copy of the history of the site in a database aside, `IMPORTED`, checked and closed: the one in use is not
 * touched. `Database.replaceWith` then puts it in place, all or nothing. Null when there is nothing to copy. Throws a
 * CopyError, or the reason of `signal`, and then nothing is left of it.
 */
export async function makeCopy(
  source: CopySource,
  sqlite: Sqlite,
  catalogues: CopyCatalogues,
  onStep: (step: CopyStep) => void,
  signal: AbortSignal,
): Promise<MadeCopy | null> {
  try {
    const database = new Database(await openImported(sqlite));
    let copy: MadeCopy | null;
    try {
      copy = await new Copying(source, database, catalogues, onStep, signal).make();
    } finally {
      await database.close();
    }
    if (copy === null) await sqlite.remove(IMPORTED);
    return copy;
  } catch (error) {
    await sqlite.remove(IMPORTED).catch(() => {});
    signal.throwIfAborted();
    throw copyError(error);
  }
}

export function copyError(error: unknown): CopyError {
  if (error instanceof CopyError) return error;
  if (error instanceof CutError) return new CopyError("network", error);
  return new CopyError(isFull(error) ? "full" : "unreadable", error);
}

class Copying {
  readonly #source: CopySource;
  readonly #database: Database;
  readonly #catalogues: CopyCatalogues;
  readonly #onStep: (step: CopyStep) => void;
  readonly #signal: AbortSignal;
  #done = 0;
  #total = 0;

  constructor(
    source: CopySource,
    database: Database,
    catalogues: CopyCatalogues,
    onStep: (step: CopyStep) => void,
    signal: AbortSignal,
  ) {
    this.#source = source;
    this.#database = database;
    this.#catalogues = catalogues;
    this.#onStep = onStep;
    this.#signal = signal;
  }

  async make(): Promise<MadeCopy | null> {
    const { skills } = this.#catalogues;
    for (let tries = 1; ; tries++) {
      const brought = await this.#export();
      if (brought === null) return null;
      if (!(await this.#archive(brought.archive))) {
        // The site read a watch meanwhile: its export has changed. What came of the archive stays.
        if (tries === TRIES) throw new CopyError("unreadable", new Error("The archive of the watches keeps changing"));
        await this.#emptyButArchive();
        continue;
      }
      this.#onStep({ step: "check" });
      // Before the seed completes the movements, as at each opening: two that it merges are still two on the site.
      const differences = await differencesOf(this.#database, brought.figures, brought.id, skills);
      this.#signal.throwIfAborted();
      await this.#addSeed();
      const figures = await figuresOf(this.#database, skills);
      // Last: what the athlete changes from now on is later.
      const copy: SiteCopy = { copiedAt: new Date().toISOString(), figures, differences };
      // A copy begins without a mark: nothing was deleted here.
      await this.#database.write([statement("delete from deletions")], save(siteCopies, copy));
      this.#signal.throwIfAborted();
      return { ...copy, given: brought.given };
    }
  }

  #addSeed() {
    return this.#database.addSeed(this.#catalogues.movements, this.#catalogues.aliases, new Date().toISOString());
  }

  /** All but the archive of the watches, whose list it gives. Null when the logbook of the site is empty. */
  async #export() {
    await this.#addSeed();
    const byKey = new Map([...(await this.#database.movements()).values()].map((m) => [m.nameKey, m]));
    const ids = new Map<string, string>();
    const id = (siteId: string) => {
      const here = ids.get(siteId);
      if (here === undefined) throw new Error("A row names a movement that did not come");
      return here;
    };
    const archive = new Map<string, string>();
    let figures: SiteFigures | undefined;
    const given = { copy: "", exportedAt: "" };
    const missing = new Set(["athlete", "movements", "wearableRecords", ...Object.keys(rowsHere)]);
    const batch = this.#batch();

    for await (const { name, kind, value } of this.#rows("/export")) {
      missing.delete(name);
      if (name === "check") {
        figures = value as SiteFigures;
        if (Object.values(figures.counts).every((n) => n === 0)) return null;
        this.#total = this.#done + expectedBytes(figures.counts);
      } else if (name === "copy" || name === "exportedAt") {
        given[name] = String(value);
      } else if (name === "athlete") {
        await batch.add(athleteHere(value), 0);
      } else if (kind !== "row") {
        // The beginning of a list, or a property that this version does not know.
      } else if (name === "movements") {
        const row = value as SiteMovement;
        const movement = movementHere(row, byKey.get(row.nameKey));
        ids.set(row.id, movement.id);
        await batch.add(movementChange(movement), 0);
      } else if (name === "wearableRecords") {
        const row = value as ListedRecord;
        archive.set(row.id, row.fetchedAt);
      } else {
        const change = rowsHere[name]?.(value, id);
        if (change) await batch.add(change, lengthOf(change));
      }
    }
    if (!figures || missing.size > 0) throw new Error(`The export has no ${[...missing, "check"].join(", ")}`);
    await batch.end();
    return { figures, id, archive, given: given.copy && given.exportedAt ? given : null };
  }

  /**
   * The archive of the watches: every record of the list that is not here yet, whatever else its parts bring. False when
   * the site no longer has one of them as the list says.
   */
  async #archive(list: ReadonlyMap<string, string>): Promise<boolean> {
    const left = new Map(list);
    for (const { id, fetched_at } of await this.#database.query("select id, fetched_at from wearable_records")) {
      if (left.get(String(id)) === fetched_at) left.delete(String(id));
      else await this.#database.write([statement("delete from wearable_records where id = ?", String(id))]);
    }
    const ids = [...left.keys()].toSorted();
    const start = this.#done;
    const sought = ids.length;
    let brought = 0;
    for (let next = ids[0]; next !== undefined; ) {
      let last = before(next);
      let after: unknown;
      const batch = this.#batch();
      for await (const { name, kind, value } of this.#rows(`/export/wearable-records?after=${last}`)) {
        if (name === "next") after = value;
        if (name !== "wearableRecords" || kind !== "row") continue;
        const record = value as WearableRecord;
        last = record.id;
        if (left.get(record.id) !== record.fetchedAt) continue;
        left.delete(record.id);
        brought++;
        this.#total = Math.max(this.#done, start + ((this.#done - start) / brought) * sought);
        await batch.add(save(wearableRecords, record), record.data.length);
      }
      await batch.end();
      if (after === undefined) throw new Error("A part of the archive does not say what follows it");
      if (after === null) break;
      // What the site gives goes up, or this would never end.
      const passed: string = last;
      if (passed < next) throw new Error("A part of the archive brought nothing");
      next = ids.find((one) => one > passed && left.has(one));
    }
    return left.size === 0;
  }

  /** The rows of an answer whose format is known, counted as they arrive. */
  async *#rows(path: string) {
    let known = false;
    for await (const row of jsonRows(this.#texts(path))) {
      if (row.name === "format") {
        if (typeof row.value !== "number") throw new Error("The format is not a number");
        if (row.value > FORMAT) throw new CopyError("version");
        known = row.value === FORMAT;
      }
      if (!known) throw new Error("The answer does not say its format first");
      yield row;
    }
  }

  async *#texts(path: string) {
    const decoder = new TextDecoder("utf-8", { fatal: true });
    for await (const bytes of this.#source.read(path, this.#signal)) {
      this.#signal.throwIfAborted();
      this.#done += bytes.length;
      this.#total = Math.max(this.#total, this.#done);
      this.#onStep({ step: "download", done: this.#done, total: this.#total });
      yield decoder.decode(bytes, { stream: true });
    }
  }

  /** Writes changes together, once there are enough of them. */
  #batch() {
    let changes: Change[] = [];
    let size = 0;
    const end = async () => {
      this.#signal.throwIfAborted();
      if (changes.length > 0) await this.#database.write(...changes);
      changes = [];
      size = 0;
    };
    return {
      end,
      add: async (change: Change, length: number) => {
        changes.push(change);
        size += length;
        if (size >= BATCH) await end();
      },
    };
  }

  async #emptyButArchive() {
    // Movements are named by the others.
    const tables = followedTables.filter((table) => table !== "wearable_records" && table !== "movements");
    await this.#database.write([...tables, "movements", "deletions"].map((table) => statement(`delete from ${table}`)));
  }
}

/** About what goes to the database: its texts and values, and the statement of each row. */
const lengthOf = (change: Change) =>
  change.reduce(
    (sum, { sql, values }) => sum + sql.length + values.reduce<number>((all, v) => all + String(v).length + 3, 0),
    0,
  );

/** The identifier just under this one: the site gives what comes after it. */
function before(id: string): string {
  const number = BigInt(`0x${id.replaceAll("-", "")}`) - 1n;
  return number
    .toString(16)
    .padStart(32, "0")
    .replace(/^(.{8})(.{4})(.{4})(.{4})/, "$1-$2-$3-$4-");
}

/** The bytes of a row in the export, measured on made-up logbooks: only a guide for the progress. */
const BYTES: Readonly<Record<string, number>> = {
  sessions: 480,
  session_parts: 500,
  strength_sets: 270,
  part_movements: 330,
  part_movement_quantities: 100,
  planned_sets: 230,
  rep_max_records: 320,
  pr_attempt_dismissals: 200,
  skill_achievements: 220,
  body_weights: 330,
  workouts: 6000,
  nights: 330,
  wearable_records: 100,
};

/** One of the archive of the watches, by itself. */
const ARCHIVED = 25_000;

/** What is still to come after the figures: 15 kB for the movements. */
export const expectedBytes = (counts: Readonly<Record<string, number>>) =>
  Object.entries(counts).reduce((sum, [table, rows]) => sum + rows * (BYTES[table] ?? 0), 15_000) +
  (counts.wearable_records ?? 0) * ARCHIVED;
