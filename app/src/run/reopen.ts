import { today } from "../clock";
import { allRuns, forgotten, runDraft } from "../data/sessionDrafts";
import type { Database } from "../storage/database";
import { sessions } from "../storage/tables";
import { opensOn, readRun } from "./kept";
import { isRunOffered } from "./offered";

/**
 * The session whose run was going on when the app was stopped, for the app to open on it; null when there is none. The
 * runs of sessions that are done or deleted are thrown away. One of another day, or that cannot be gone on with, is kept:
 * « Lancer » leads to it, and says so.
 */
export async function runToReopen(data: Database, now: number): Promise<string | null> {
  let last: { readonly id: string; readonly at: number } | null = null;
  const useless: string[] = [];
  for (const { sessionId, content } of await allRuns(data)) {
    const session = await data.find(sessions, sessionId);
    if (!session?.isPlanned) useless.push(sessionId);
    const kept = readRun(content);
    if (kept && session && isRunOffered(session, today()) && opensOn(kept, session, now) && kept.at > (last?.at ?? 0))
      last = { id: sessionId, at: kept.at };
  }
  if (useless.length > 0) await data.write(...useless.map((id) => forgotten(runDraft(id))));
  return last?.id ?? null;
}
