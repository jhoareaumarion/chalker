import { type Database, remove, save } from "../storage/database";
import { sessionDrafts } from "../storage/tables";

// What is typed of a session before it is saved, one draft for a new session and one for each that is being corrected;
// and the progress of a run, one for each session that is being done. Android may stop the app at any time, and an
// update stops it too.

/** The draft of a new session; one that is corrected has the id of the session. */
export const NEW_SESSION = "new";

const RUN = "run:";

/** The draft that holds the progress of the run of a session (src/run/). */
export const runDraft = (sessionId: string) => `${RUN}${sessionId}`;

/** A session half typed, or one half done: the only place that tells a draft from another. */
export const draftKind = (id: string): "typed" | "run" => (id.startsWith(RUN) ? "run" : "typed");

/** The runs begun and neither saved nor left, by the id of their session. */
export const allRuns = async (data: Database) =>
  (await data.all(sessionDrafts))
    .filter(({ id }) => draftKind(id) === "run")
    .map(({ id, content }) => ({ sessionId: id.slice(RUN.length), content }));

/** Whether a session is half done. A run whose session has gone cannot be ended, and is none. */
export async function isRunning(data: Database): Promise<boolean> {
  for (const { sessionId } of await allRuns(data)) {
    if ((await data.query("select 1 from sessions where id = ?", sessionId)).length > 0) return true;
  }
  return false;
}

/** Which kinds of drafts there are. */
export async function draftKinds(data: Database) {
  const kinds = (await data.all(sessionDrafts)).map(({ id }) => draftKind(id));
  return { typed: kinds.includes("typed"), run: kinds.includes("run") };
}

/** The text of a draft, null when there is none. */
export const readDraft = async (data: Database, id: string) => (await data.find(sessionDrafts, id))?.content ?? null;

/** What takes a draft away: give it to the `write` that saves the session, so that one never goes without the other. */
export const forgotten = (id: string) => remove(sessionDrafts, id);

/** The least time between two writes while the athlete types, in milliseconds. */
export const DRAFT_PAUSE = 300;

export interface DraftKeeper {
  /** Writes it at once, or with what follows it when one was written just before. Null takes the draft away. */
  keep(content: string | null): void;
  /** Writes what waits, now: the page is left, or the app goes to the back. */
  flush(): void;
  /** Writes nothing more of what waits, and is done once the last write is: before the session is saved. */
  stop(): Promise<void>;
}

/** For the logbook that is there now: nothing is written in another one. `exists`: whether the draft is there already. `failed` is told when one could not be written. */
export function draftKeeper(
  data: Database,
  id: string,
  exists: boolean,
  failed: (error: unknown) => void,
): DraftKeeper {
  const logbook = data.logbook.get();
  let there = exists;
  let waiting: { readonly content: string | null } | null = null;
  let pause: ReturnType<typeof setTimeout> | undefined;
  let last: Promise<void> = Promise.resolve();

  function flush() {
    clearTimeout(pause);
    pause = undefined;
    if (waiting === null) return;
    const { content } = waiting;
    waiting = null;
    last = last
      .then(async () => {
        if (content === null) {
          if (there) await data.writeIn(logbook, forgotten(id));
          there = false;
          return;
        }
        if (there) return data.keepDraft(id, content, logbook);
        await data.writeIn(logbook, save(sessionDrafts, { id, content }));
        there = true;
      })
      .catch(failed);
  }

  return {
    keep(content) {
      waiting = { content };
      if (pause !== undefined) return;
      flush();
      pause = setTimeout(flush, DRAFT_PAUSE);
    },
    flush,
    stop() {
      clearTimeout(pause);
      pause = undefined;
      waiting = null;
      return last;
    },
  };
}
