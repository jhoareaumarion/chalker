import { type Database, remove, save } from "../storage/database";
import { sessionDrafts } from "../storage/tables";

// What is typed of a session before it is saved, one draft for a new session and one for each that is being corrected.
// Android may stop the app at any time: each change is written at once, and never waits for a moment that may not come.

/** The draft of a new session; one that is corrected has the id of the session. */
export const NEW_SESSION = "new";

/** The text of a draft, null when there is none. */
export const readDraft = async (data: Database, id: string) => (await data.find(sessionDrafts, id))?.content ?? null;

/** What takes a draft away: give it to the `write` that saves the session, so that one never goes without the other. */
export const forgotten = (id: string) => remove(sessionDrafts, id);

export interface DraftKeeper {
  /** Writes it now, or right after the one being written: what came in between is left out. */
  keep(content: string): void;
  /** Once what was given is written. Nothing is, after `stop`. */
  stop(): Promise<void>;
}

/** `failed` is told when a draft could not be written: the athlete is not left to think that it is. */
export function draftKeeper(data: Database, id: string, failed: (error: unknown) => void): DraftKeeper {
  let waiting: string | null = null;
  let writing: Promise<void> | null = null;
  let stopped = false;
  async function writeAll() {
    while (waiting !== null) {
      const content = waiting;
      waiting = null;
      await data.write(save(sessionDrafts, { id, content })).catch(failed);
    }
    writing = null;
  }
  return {
    keep(content) {
      if (stopped) return;
      waiting = content;
      writing ??= writeAll();
    },
    stop() {
      stopped = true;
      return writing ?? Promise.resolve();
    },
  };
}
