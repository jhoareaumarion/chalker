import { BackupError, type Backups, KEPT } from "../backup/backup";
import type { RecoveryKey } from "../backup/recovery-key";
import type { MovementAliases } from "../rules/movement-aliases";
import type { MovementCatalogue } from "../rules/movement-catalogue";
import type { SkillCatalogue } from "../rules/skill-catalogue";
import { figuresOf } from "../site-copy/check";
import { isBegun } from "../storage/begun";
import type { Database } from "../storage/database";
import { isFull } from "../storage/full";
import { RESTORED } from "../storage/open";
import { type Sqlite, statement } from "../storage/sqlite";
import type { CopyFigures } from "../storage/tables";
import { store } from "../store";
import { type Lost, lostBy, type Summary, summaryOf } from "./lost";

/** A backup to restore, wherever its file comes from: the homelab, or a file that the athlete kept (src/files/). */
export interface Picked {
  /** When the homelab received it; null when nobody knows. */
  readonly receivedAt: string | null;
  /** Its file is on the phone already: nothing is downloaded. */
  readonly local?: true;
  /** Brings its file, once: another key is tried on the same one. Fails with a code of `problems`. */
  file(onProgress: (done: number, total: number) => void, signal: AbortSignal): Promise<string>;
  /** Deletes what `file` brought. */
  release(): Promise<void>;
  /** Left out, the backups of this phone stay as they are. */
  readonly backups?: {
    /** Just before the logbook is replaced: none is made until one of the two others. */
    hold(): Promise<void>;
    /** The logbook is as it was. */
    release(): Promise<void>;
    /** The logbook is in place: they go on from this phone, with the key that opened it or, "own", with that of the phone. */
    goOn(key: RecoveryKey | typeof KEPT): Promise<"same" | "own">;
  };
}

export type RestoreProblem =
  | "network"
  | "signedOut"
  | "unavailable"
  /** The homelab no longer has it. */
  | "gone"
  | "newer"
  | "damaged"
  | "full"
  | "failed";

export type RestoreStep =
  | { readonly step: "download"; readonly done: number; readonly total: number }
  | { readonly step: "open" }
  | { readonly step: "place" };

export type RestoreState =
  | { readonly at: "none" }
  | { readonly at: "running"; readonly step: RestoreStep }
  /** The key has to be typed: `wrong` when one was, null when it is only that this phone has not the right one. */
  | { readonly at: "key"; readonly wrong: boolean }
  /** There is a logbook on this phone: the athlete decides. `lost` is null when the backup has everything. */
  | { readonly at: "question"; readonly here: Summary; readonly there: Summary; readonly lost: Lost | null }
  | { readonly at: "failed"; readonly problem: RestoreProblem }
  | {
      readonly at: "restored";
      readonly figures: CopyFigures;
      readonly last: string | null;
      /** With which key the backups go on; "off" when they could not, null when they were not asked to. */
      readonly backups: "same" | "own" | "off" | null;
    };

export interface RestoreCatalogues {
  readonly movements: MovementCatalogue;
  readonly aliases: MovementAliases;
  readonly skills: SkillCatalogue;
}

const problems: Readonly<Record<string, RestoreProblem>> = {
  offline: "network",
  cut: "network",
  "signed-out": "signedOut",
  refused: "unavailable",
  unavailable: "unavailable",
  gone: "gone",
  damaged: "damaged",
  "no-room": "full",
};

function problemOf(error: unknown): RestoreProblem {
  if (error instanceof BackupError) return error.problem === "newer" ? "newer" : "damaged";
  return problems[String((error as { code?: unknown } | null)?.code)] ?? (isFull(error) ? "full" : "failed");
}

const none: RestoreState = { at: "none" };

/**
 * Restoring a backup (5d to 6c of sauvegarde-ecrans.html). It is read aside, in `RESTORED`, checked, then put in place
 * in one transaction, as the copy of the site: until then, and after any failure, the logbook of the phone is whole.
 */
export function restoring(
  backups: Pick<Backups, "open" | "discard">,
  sqlite: Sqlite,
  data: () => Promise<Database>,
  catalogues: () => RestoreCatalogues,
) {
  const state = store<RestoreState>(none);
  let picked: Picked | null = null;
  let path: string | null = null;
  let stopping = new AbortController();
  /** What was read aside, while the athlete is asked. */
  let read: { key: RecoveryKey | typeof KEPT; figures: CopyFigures; there: Summary } | null = null;
  // One that was stopped is still tidying up when the next one starts: both have the same database aside.
  let last: Promise<unknown> = Promise.resolve();
  const inTurn = (work: () => Promise<void>) => {
    const done = last.then(work);
    last = done.catch(() => {});
    return done;
  };

  const running = (step: RestoreStep) => state.set({ at: "running", step });

  async function download(from: Picked, signal: AbortSignal): Promise<string> {
    return from.file((done, total) => {
      if (!signal.aborted) running({ step: "download", done, total });
    }, signal);
  }

  async function place({ key, figures, there }: NonNullable<typeof read>, from: Picked) {
    running({ step: "place" });
    const held = from.backups;
    await held?.hold();
    try {
      await (await data()).replaceWith(sqlite, RESTORED);
    } catch (error) {
      await held?.release().catch(() => {});
      throw error;
    }
    // The logbook is there, whatever comes next.
    const goOn = (await held?.goOn(key).catch(() => "off" as const)) ?? null;
    await from.release().catch(() => {});
    state.set({ at: "restored", figures, last: there.last, backups: goOn });
    picked = null;
    path = null;
  }

  async function open(from: Picked, key: RecoveryKey | typeof KEPT, signal: AbortSignal) {
    path ??= await download(from, signal);
    signal.throwIfAborted();
    running({ step: "open" });
    const aside = await backups.open(path, key);
    let question: Extract<RestoreState, { at: "question" }> | null = null;
    try {
      const { movements, aliases, skills } = catalogues();
      // Its movements are those of the version of the app that made it.
      await aside.addSeed(movements, aliases, new Date().toISOString());
      // A passage to the app that was not over is of the phone that began it: this one copies again.
      await aside.write([statement("delete from site_switches where switched_at is null")]);
      const there = await summaryOf(aside);
      read = { key, figures: await figuresOf(aside, skills), there };
      const here = await data();
      if (await isBegun(here)) {
        const lost = await lostBy(here, aside);
        const any = lost.sessions + lost.others + lost.drafts > 0 || lost.run || lost.received;
        question = { at: "question", here: await summaryOf(here), there, lost: any ? lost : null };
      }
    } finally {
      await aside.close();
    }
    signal.throwIfAborted();
    if (question) state.set(question);
    else await place(read, from);
  }

  const drop = async () => {
    read = null;
    await backups.discard().catch(() => {}); // else at the next opening
  };

  async function forget() {
    const former = picked;
    picked = null;
    path = null;
    await drop();
    await former?.release().catch(() => {});
  }

  return {
    get: state.get,
    subscribe: state.subscribe,

    /** Reads this one with the key, that of the phone or the one that was typed. Nothing when one is under way. */
    async start(from: Picked, key: RecoveryKey | typeof KEPT) {
      if (state.get().at === "running") return;
      stopping = new AbortController();
      const { signal } = stopping;
      const here = from.local || (picked === from && path !== null);
      running(here ? { step: "open" } : { step: "download", done: 0, total: 0 });
      await inTurn(async () => {
        if (signal.aborted) return;
        if (picked !== from) await forget();
        picked = from;
        try {
          await open(from, key, signal);
        } catch (error) {
          await drop();
          if (signal.aborted) return;
          const code = error instanceof BackupError ? error.problem : (error as { code?: unknown } | null)?.code;
          if (code === "wrong-key" || code === "no-key") state.set({ at: "key", wrong: key !== KEPT });
          else state.set({ at: "failed", problem: problemOf(error) });
        }
      });
    },

    /** « Effacer et remplacer ». */
    async confirm() {
      const [now, from] = [read, picked];
      if (state.get().at !== "question" || !now || !from) return;
      running({ step: "place" });
      await inTurn(async () => {
        try {
          await place(now, from);
        } catch (error) {
          await drop();
          state.set({ at: "failed", problem: problemOf(error) });
        }
      });
    },

    /** « Arrêter », « Annuler », or a screen that is left: what was read is deleted. Not once it is being put in place. */
    leave() {
      const now = state.get();
      if (now.at === "running" && now.step.step === "place") return;
      stopping.abort(new Error("The restore was stopped"));
      state.set(none);
      void inTurn(forget);
    },
  };
}
