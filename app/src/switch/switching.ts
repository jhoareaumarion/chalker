import { HomelabError } from "../account/homelab";
import type { Posted, PostTo } from "../account/phone";
import type { StoredBackup } from "../backup/phone";
import { isRunning } from "../data/sessionDrafts";
import { entriesSince, erasesNothing } from "../site-copy/check";
import {
  type CopyCatalogues,
  type CopyProblem,
  type CopySource,
  type CopyStep,
  copyError,
  type MadeCopy,
  makeCopy,
} from "../site-copy/copy";
import { readLastCopy } from "../site-copy/copying";
import type { Turn } from "../site-copy/turn";
import { type Change, type Database, save } from "../storage/database";
import { erasure } from "../storage/erase";
import { mark } from "../storage/mark";
import { IMPORTED } from "../storage/open";
import { type Sqlite, statement } from "../storage/sqlite";
import { type CopyDifference, type LeftOut, type SiteSwitch, siteSwitches } from "../storage/tables";
import { store } from "../store";
import { type Comparison, compare } from "./compare";
import { keepPhones, keepSites, newSwitch, withSite } from "./place";
import { jsonIn, type Site, siteIn } from "./site";
import type { Where } from "./where";

// The passage from the site to the app (#1139), from the copy to the switch. The step it is at is never kept: it is
// worked out from what is in the logbook (`passageOf`), so that the app may be stopped anywhere.

/** The copy, on the screen. */
export type SwitchCopy =
  | { readonly at: "none" }
  | { readonly at: "running"; readonly step: CopyStep }
  /** A session is half done here: it is ended first. */
  | { readonly at: "run" }
  /** Both sides have something new. */
  | { readonly at: "choose"; readonly comparison: Comparison; readonly base: string | null }
  | { readonly at: "placing" }
  /** The copy is not what the site has, or this logbook lacks something of it: nothing was kept. */
  | { readonly at: "difference"; readonly differences: readonly CopyDifference[]; readonly kept: SiteSwitch["kept"] }
  | { readonly at: "failed"; readonly problem: CopyProblem; readonly done: number; readonly total: number }
  /** There is no logbook on the site. */
  | { readonly at: "empty" }
  /** The logbook is in an app already: `useStore(where)` says since when. */
  | { readonly at: "elsewhere" }
  | { readonly at: "copied" };

/** The question to the server, on the screen. */
export type Asking =
  | "none"
  | "asking"
  /** Something changed on the site after the copy (7a). */
  | "changed"
  /** No backup holds the logbook as it is: another one is made first (6). */
  | "backup"
  /** The answer was lost, and the site cannot say (7b). */
  | "unconfirmed"
  /** The site does not answer, or not as it should. Nothing changed. */
  | "unavailable"
  | "signedOut"
  | "refused"
  /** The switch was made on another phone (11). */
  | "elsewhere"
  | "done";

/** What is done, and what is next (8). */
export interface Passage {
  readonly row: SiteSwitch;
  /** The backup that holds this logbook as it is now, made after the copy. */
  readonly backup: StoredBackup | null;
  readonly next: "key" | "backup" | "confirm" | "ask" | "done";
}

export interface Switching {
  readonly source: CopySource;
  readonly sqlite: Sqlite;
  readonly data: () => Promise<Database>;
  readonly catalogues: () => CopyCatalogues;
  readonly turn: Turn;
  readonly where: Pick<Where, "ask" | "told">;
  readonly post: (to: PostTo, value: unknown) => Promise<Posted>;
  /**
   * The backups that this phone has asked to switch with. Kept by the phone, outside the logbook: a new copy leaves them,
   * and a backup restored on another phone does not bring them.
   */
  readonly asked: { read(): readonly string[]; add(id: string): void };
  readonly backing: {
    get(): { readonly on: boolean; readonly last?: (StoredBackup & { readonly mark?: string }) | undefined };
    now(): Promise<void>;
  };
}

/** The passage that is in the logbook; null when none was begun, or when the site undid it. */
export const readSwitch = async (data: Database): Promise<SiteSwitch | null> =>
  (await data.all(siteSwitches))[0] ?? null;

/** Whether something was noted since the copy. */
const entriesOf = async (data: Database, since: string) => !erasesNothing(await entriesSince(data, since));

const problems: Readonly<Record<HomelabError["problem"], CopyProblem>> = {
  offline: "network",
  "signed-out": "signedOut",
  "not-member": "refused",
  "unknown-athlete": "noLogbook",
  unavailable: "unavailable",
};

/** The figure of src/storage/mark.ts for the logbook as it is. */
async function markOf(data: Database): Promise<string | null> {
  const value = Object.values((await data.query(mark))[0] ?? {})[0];
  return value == null ? null : String(value);
}

const sameComparison = (a: Comparison, b: Comparison) => JSON.stringify(told(a)) === JSON.stringify(told(b));
const told = ({ here, there, keeps }: Comparison) => [here, there.rows, keeps];

export function switching({ source, sqlite, data, catalogues, turn, where, post, asked, backing }: Switching) {
  const copyState = store<SwitchCopy>({ at: "none" });
  const asking = store<Asking>("none");
  let stopping = new AbortController();
  /** What waits for the choice of the athlete. */
  let waiting: { readonly made: MadeCopy; readonly first: boolean; readonly comparison: Comparison } | null = null;

  const drop = () => sqlite.remove(IMPORTED).catch(() => {}); // else at the next opening

  async function compareNow(first: boolean) {
    const database = await data();
    const seen = database.changes.get();
    const base = (await readLastCopy(database))?.copiedAt ?? null;
    const known = (await readSwitch(database))?.leftOut ?? [];
    const comparison = await withSite(sqlite, (site) => compare(database, site, base, known));
    return { database, seen, base, known, comparison, first };
  }

  /** Puts in place the logbook that goes on, or asks which. `chosen` is what the athlete answered, and to what. */
  async function settle(made: MadeCopy, first: boolean, chosen?: { kept: SiteSwitch["kept"]; of: Comparison }) {
    for (;;) {
      const { database, seen, base, known, comparison } = await compareNow(first);
      const { keeps } = comparison;
      const answered = chosen && sameComparison(chosen.of, comparison);
      if (keeps === "ask" && !answered) {
        waiting = { made, first, comparison };
        return copyState.set({ at: "choose", comparison, base });
      }
      const kept = keeps === "ask" && chosen ? chosen.kept : keeps === "site" ? "site" : "phone";
      if (kept === "site" && (await isRunning(database))) {
        await drop();
        return copyState.set({ at: "run" });
      }
      copyState.set({ at: "placing" });
      const leftOut: readonly LeftOut[] = kept === "site" ? [] : [...known, ...comparison.there.rows];
      const begun = newSwitch(made, kept, leftOut, first);
      if (begun === null) throw new HomelabError("unavailable"); // the site says where the logbook is, and not its copy
      if (kept === "site") {
        if (await keepSites(database, sqlite, begun, seen, base)) return copyState.set({ at: "copied" });
        continue;
      }
      const lacks = await keepPhones(database, sqlite, begun, seen);
      if (lacks === false) continue;
      if (lacks.length === 0) return copyState.set({ at: "copied" });
      await drop();
      return copyState.set({ at: "difference", differences: lacks, kept: "phone" });
    }
  }

  /** Runs one step of the copy: a failure is said, and nothing aside is left behind. */
  function step(signal: AbortSignal, received: { done: number; total: number }, work: () => Promise<unknown>) {
    return turn(async () => {
      if (signal.aborted) return;
      try {
        await work();
      } catch (error) {
        await drop();
        if (signal.aborted) return;
        const problem = error instanceof HomelabError ? problems[error.problem] : copyError(error).problem;
        copyState.set(problem === "noLogbook" ? { at: "empty" } : { at: "failed", problem, ...received });
      }
    });
  }

  /** Changes the row that is there, in the logbook that it was read in. */
  async function change(to: (row: SiteSwitch) => SiteSwitch | null): Promise<void> {
    const database = await data();
    await database.changeIn(database.logbook.get(), async (read): Promise<readonly Change[]> => {
      const [row] = await read(siteSwitches, "true");
      const next = row && to(row);
      if (!row || next === row) return [];
      return [next ? save(siteSwitches, next) : [statement("delete from site_switches")]];
    });
  }

  const unasked = (row: SiteSwitch): SiteSwitch => ({ ...row, backupId: null, backupReceivedAt: null, askedAt: null });

  /** The site has switched with our backup: written down, whatever was noted since. The next backup leaves by itself. */
  async function finish(site: Site): Promise<Asking> {
    await change((row) => ({
      ...row,
      // Asked before a new copy, which left these two empty: the row is then of that first question.
      ...(row.backupId !== site.switchedWith && { backupId: site.switchedWith, backupReceivedAt: null }),
      askedAt: row.askedAt ?? new Date().toISOString(),
      switchedAt: site.switchedAt,
      deletionFrom: site.deletionFrom,
    }));
    // At once, when the app stays open; else the worker sees that the mark has moved.
    if (backing.get().on) void backing.now().catch(() => {});
    return "done";
  }

  /** Also a request that this phone gave up on, and that the site did after a newer copy was made here. */
  const isOurs = (site: Site, row: SiteSwitch): boolean =>
    (site.state === "switched" || site.state === "deleted") &&
    site.switchedAt !== null &&
    site.switchedWith !== null &&
    (site.switchedWith === row.backupId || asked.read().includes(site.switchedWith));

  /**
   * The switch is on another phone: this one has begun nothing. A copy that was only for the switch still waits, or the
   * next opening would take it for the logbook.
   */
  async function elsewhere(): Promise<Asking> {
    await change((row) => (row.switchedAt === null && !row.first ? null : row));
    return "elsewhere";
  }

  /** What the site says of a question whose answer is not known; null when it still waits for the switch. */
  async function settled(row: SiteSwitch): Promise<Asking | null> {
    const site = await where.ask();
    if (site === null || site.state === "open") return null;
    return isOurs(site, row) ? finish(site) : elsewhere();
  }

  const refused = (error: unknown): Asking | null => {
    if (!(error instanceof HomelabError)) return null;
    if (error.problem === "signed-out") return "signedOut";
    return error.problem === "not-member" || error.problem === "unknown-athlete" ? "refused" : null;
  };

  /** Names the backup that holds the logbook at this very moment, and writes it down. Null when none does. */
  async function nameBackup(): Promise<SiteSwitch | null> {
    const database = await data();
    for (;;) {
      const seen = database.changes.get();
      const row = await readSwitch(database);
      if (!row) return null;
      const last = await goodBackup(database, row);
      if (!last) return null;
      const named: SiteSwitch = {
        ...row,
        backupId: last.id,
        backupReceivedAt: new Date(last.receivedAt).toISOString(),
        askedAt: new Date().toISOString(),
      };
      // Nothing was noted between the two readings and this writing.
      if (!(await database.writeIf(seen, save(siteSwitches, named)))) continue;
      asked.add(last.id);
      return named;
    }
  }

  async function goodBackup(database: Database, row: SiteSwitch): Promise<StoredBackup | null> {
    const { on, last } = backing.get();
    if (!on || !last?.mark || last.mark !== (await markOf(database))) return null;
    // Both by the clock of the server.
    return Date.parse(last.receivedAt) > Date.parse(row.exportedAt) ? last : null;
  }

  async function request(): Promise<Asking> {
    let row = await readSwitch(await data());
    if (!row) return "none";
    if (row.switchedAt !== null) return "done";
    if (row.askedAt !== null) {
      // It was asked already, and the app never heard the answer.
      const known = await settled(row);
      if (known) return known;
    } else row = await nameBackup();
    if (!row) return "backup";
    let answer: Posted;
    try {
      answer = await post("switch", { copy: row.copy, backup: row.backupId });
    } catch (error) {
      const why = refused(error);
      if (why) return why;
      // Cut, or a server in between: only the site knows.
      const known = await settled(row);
      if (known) return known;
      return error instanceof HomelabError && error.problem === "offline" ? "unconfirmed" : "unavailable";
    }
    const body = jsonIn(answer.body);
    if (answer.status === 200) {
      const site = siteIn(body);
      if (site && isOurs(site, row)) {
        where.told(site);
        return finish(site);
      }
      return (await settled(row)) ?? "unconfirmed";
    }
    switch ((body as { error?: unknown } | null)?.error) {
      case "site_changed":
        await change(unasked);
        return "changed";
      case "backup_needed":
        await change(unasked);
        return "backup";
      case "already_switched":
        return (await settled(row)) ?? "unavailable";
      default:
        return "unavailable";
    }
  }

  return {
    copy: { get: copyState.get, subscribe: copyState.subscribe },
    asking: { get: asking.get, subscribe: asking.subscribe },

    /** « Copier mon carnet ». `first`: at the first opening, where there is no logbook yet. Nothing when one is under way. */
    async start({ first = false } = {}): Promise<void> {
      const now = copyState.get();
      if (now.at === "running" || now.at === "placing") return;
      stopping = new AbortController();
      const { signal } = stopping;
      waiting = null;
      asking.set("none");
      const received = { done: 0, total: 0 };
      copyState.set({ at: "running", step: { step: "download", ...received } });
      await step(signal, received, async () => {
        const site = await where.ask();
        signal.throwIfAborted();
        if (site === null) throw new HomelabError("unavailable");
        // Asked for before, and done: there is nothing to copy any more.
        const row = await readSwitch(await data());
        if (row && row.switchedAt === null && isOurs(site, row)) {
          copyState.set({ at: "none" });
          return asking.set(await finish(site));
        }
        if (site.state === "none") return copyState.set({ at: "empty" });
        if (site.state !== "open") return copyState.set({ at: "elsewhere" });
        const made = await makeCopy(
          source,
          sqlite,
          catalogues(),
          (one) => {
            if (signal.aborted) return;
            if (one.step === "download") Object.assign(received, { done: one.done, total: one.total });
            copyState.set({ at: "running", step: one });
          },
          signal,
        );
        signal.throwIfAborted();
        if (made === null) return copyState.set({ at: "empty" });
        if (made.differences.length > 0) {
          await drop();
          return copyState.set({ at: "difference", differences: made.differences, kept: "site" });
        }
        await settle(made, first);
      });
    },

    /** The logbook to keep (4). Asked again when something was noted since the question. */
    async choose(kept: SiteSwitch["kept"]): Promise<void> {
      const now = waiting;
      if (copyState.get().at !== "choose" || !now) return;
      waiting = null;
      copyState.set({ at: "placing" });
      await step(stopping.signal, { done: 0, total: 0 }, () =>
        settle(now.made, now.first, { kept, of: now.comparison }),
      );
    },

    /** « Plus tard », or the page is left: a copy that is not in place is dropped. Not while it is being put there. */
    leave() {
      const { at } = copyState.get();
      if (at === "placing") return;
      stopping.abort(new Error("The copy was stopped"));
      waiting = null;
      if (at === "running" || at === "choose") void turn(drop);
      copyState.set({ at: "none" });
      if (asking.get() !== "asking") asking.set("none");
    },

    /** Where the passage is; null without one. A switch that the site undid is over. */
    async passage(site: Site | null = null): Promise<Passage | null> {
      const database = await data();
      const row = await readSwitch(database);
      if (!row || (row.switchedAt !== null && site?.undone?.switchedAt === row.switchedAt)) return null;
      const backup = await goodBackup(database, row);
      const next =
        row.switchedAt !== null
          ? "done"
          : row.askedAt !== null
            ? "ask"
            : !backing.get().on
              ? "key"
              : backup
                ? "confirm"
                : "backup";
      return { row, backup, next };
    },

    /** « Passer à l’appli », and « Réessayer » after a lost answer: the same question, as often as needed. */
    async confirm(): Promise<void> {
      if (asking.get() === "asking") return;
      asking.set("asking");
      asking.set(await request().catch((error: unknown) => refused(error) ?? "unconfirmed"));
    },

    /** « Je n’ai plus ma clé », on a first opening: the copy that waits here becomes the logbook. False without one. */
    async keepCopy(): Promise<boolean> {
      let kept = false;
      await change((row) => {
        kept = row.first && row.switchedAt === null;
        return kept ? null : row;
      });
      return kept;
    },

    /**
     * « Commencer un nouveau carnet » in place of the copy that waits here: it goes, whole. Only while the site says that
     * it is the logbook, and as long as nothing was noted in the copy.
     */
    async giveUp(): Promise<"done" | "offline" | "unavailable" | "kept"> {
      const database = await data();
      const logbook = database.logbook.get();
      try {
        if ((await where.ask())?.state !== "open") return "kept";
      } catch (error) {
        return error instanceof HomelabError && error.problem === "offline" ? "offline" : "unavailable";
      }
      const seen = database.changes.get();
      const row = await readSwitch(database);
      if (!row?.first || row.switchedAt !== null || database.logbook.get() !== logbook) return "kept";
      if (await entriesOf(database, row.copiedAt)) return "kept";
      return (await database.writeIf(seen, erasure)) ? "done" : "kept";
    },

    /** At the opening and on a return, once somebody is signed in: a switch that was asked for may be done. Asks nothing new. */
    async resume(): Promise<void> {
      const row = await readSwitch(await data());
      const now = asking.get();
      // After a new copy too: what was asked before it may have been done since.
      if (!row || (row.askedAt === null && asked.read().length === 0) || row.switchedAt !== null) return;
      if (now !== "none" && now !== "unconfirmed") return;
      asking.set("asking");
      asking.set((await settled(row).catch(() => null)) ?? now);
    },
  };
}
