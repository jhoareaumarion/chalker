import type { Database } from "../storage/database";
import { IMPORTED } from "../storage/open";
import type { Sqlite } from "../storage/sqlite";
import { type SiteCopy, siteCopies } from "../storage/tables";
import { store } from "../store";
import { type Erased, entriesSince, erasesNothing } from "./check";
import { type CopyCatalogues, type CopyProblem, type CopySource, type CopyStep, copyError, makeCopy } from "./copy";

export type CopyState =
  | { readonly at: "none" }
  | { readonly at: "running"; readonly step: CopyStep | { readonly step: "place" } }
  | { readonly at: "empty" }
  | {
      readonly at: "failed";
      readonly problem: Exclude<CopyProblem, "noLogbook">;
      readonly done: number;
      readonly total: number;
    }
  /** The copy is whole, but not in place: the athlete keeps it or not. */
  | { readonly at: "difference"; readonly copy: SiteCopy; readonly placing: boolean }
  /** Something was noted here since the athlete was asked: the copy is dropped, and they are asked again. */
  | { readonly at: "asks"; readonly erased: Erased }
  | { readonly at: "copied"; readonly copy: SiteCopy };

const none: CopyState = { at: "none" };

/** The copy this logbook comes from; null when it does not come from the site. */
export const readLastCopy = async (database: Database): Promise<SiteCopy | null> =>
  (await database.all(siteCopies))[0] ?? null;

/** The copy under way, whatever is on the screen. `former` is the one it replaces. */
export function siteCopying(
  source: CopySource,
  sqlite: Sqlite,
  data: () => Promise<Database>,
  catalogues: () => CopyCatalogues,
) {
  const state = store<CopyState>(none);
  const former = store<SiteCopy | null>(null);
  let stopping: AbortController | null = null;
  let accepted: Erased | null = null;
  // One that was stopped is still tidying up when the next one starts: both have the same database aside.
  let last: Promise<unknown> = Promise.resolve();
  const inTurn = (work: () => Promise<unknown>) => {
    const done = last.then(work);
    last = done.catch(() => {});
    return done;
  };
  const drop = () => inTurn(() => sqlite.remove(IMPORTED)).catch(() => {}); // else at the next opening

  const failed = (problem: CopyProblem, { done, total }: { done: number; total: number }) =>
    state.set(problem === "noLogbook" ? { at: "empty" } : { at: "failed", problem, done, total });

  async function place(copy: SiteCopy, received: { done: number; total: number }) {
    try {
      const database = await data();
      for (let placed = false; !placed; ) {
        const seen = database.changes.get();
        const erased = await toErase();
        // What a reading brings meanwhile is no entry, and the next reading brings it again.
        if (erased && !isAccepted({ ...erased, received: accepted?.received ?? false })) {
          await sqlite.remove(IMPORTED).catch(() => {});
          return state.set({ at: "asks", erased });
        }
        placed = await database.replaceWith(sqlite, IMPORTED, seen);
      }
      accepted = null;
      state.set({ at: "copied", copy });
    } catch (error) {
      await sqlite.remove(IMPORTED).catch(() => {});
      failed(copyError(error).problem, received);
    }
  }

  /** What came, for the message of a failure. */
  let received = { done: 0, total: 0 };

  const lastCopy = async () => readLastCopy(await data());

  /** What a new copy would erase, for the question before it; null when nothing was noted here. */
  async function toErase(): Promise<Erased | null> {
    const erased = await entriesSince(await data(), (await lastCopy())?.copiedAt ?? null);
    return erasesNothing(erased) ? null : erased;
  }

  /** The progress of a run is never erased: the athlete ends it, or leaves it, first. */
  const isAccepted = (erased: Erased) =>
    erasesNothing(erased) || (!erased.run && JSON.stringify(erased) === JSON.stringify(accepted));

  return {
    get: state.get,
    subscribe: state.subscribe,
    former: { get: former.get, subscribe: former.subscribe },

    toErase,

    /** The same, but null also when the athlete has accepted it: what was noted after the answer is asked about. */
    async toAsk(): Promise<Erased | null> {
      const erased = await toErase();
      return erased && !isAccepted(erased) ? erased : null;
    },

    /** The athlete accepts that the next copy erases this. */
    accept(erased: Erased | null) {
      accepted = erased;
    },

    /** Copies the logbook of the site, and puts it in place when everything matches. Nothing when one is under way. */
    async start() {
      const now = state.get();
      if (now.at === "running" || (now.at === "difference" && now.placing)) return;
      if (now.at === "difference") void drop();
      const mine = new AbortController();
      stopping = mine;
      received = { done: 0, total: 0 };
      const show = (step: CopyStep) => {
        if (mine.signal.aborted) return;
        if (step.step === "download") received = step;
        const before = state.get();
        // Android would draw every piece: a change of the figures shown is enough.
        if (before.at === "running" && shown(before.step) === shown(step)) return;
        state.set({ at: "running", step });
      };
      show({ step: "download", done: 0, total: 0 });
      try {
        await inTurn(async () => {
          mine.signal.throwIfAborted();
          former.set(await lastCopy());
          const copy = await makeCopy(source, sqlite, catalogues(), show, mine.signal);
          if (mine.signal.aborted) return void sqlite.remove(IMPORTED).catch(() => {});
          if (copy === null) return state.set({ at: "empty" });
          if (copy.differences.length > 0) return state.set({ at: "difference", copy, placing: false });
          state.set({ at: "running", step: { step: "place" } });
          await place(copy, received);
        });
      } catch (error) {
        if (mine.signal.aborted) return;
        failed(copyError(error).problem, received);
      }
    },

    /** « Garder cette copie », though it is not the same as the site. */
    async keep() {
      const now = state.get();
      if (now.at !== "difference" || now.placing) return;
      state.set({ ...now, placing: true });
      await place(now.copy, received);
    },

    /** « Arrêter », or a screen that is left: what is not in place is dropped. */
    leave() {
      const now = state.get();
      if (now.at === "running" && now.step.step === "place") return;
      if (now.at === "difference") {
        if (now.placing) return;
        void drop();
      }
      stopping?.abort(new Error("The copy was stopped"));
      accepted = null;
      state.set(none);
    },
  };
}

/** Whole megabytes, at least one to receive: « 3 / 8 ». */
export const megabytes = ({ done, total }: { done: number; total: number }) => ({
  done: Math.round(done / 1e6),
  total: Math.max(1, Math.round(total / 1e6)),
});

const shown = (step: CopyStep | { readonly step: "place" }) => {
  if (step.step !== "download") return step.step;
  const { done, total } = megabytes(step);
  return `${done} ${total}`;
};
