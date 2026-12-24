import { readDraft } from "../../data/sessionDrafts";
import { allMovements } from "../../data/shared";
import { stepsCorrectionOf } from "../../rules/steps-correct";
import type { Database } from "../../storage/database";
import { readSavedParts, readSource } from "../entry/source";
import { rowsOf } from "../sessions/readSessions";

/** All that the correction of a session reads; `gone` when there is none with this id. */
export async function readCorrection(data: Database, id: string) {
  const [row] = await rowsOf(data, "id = ?", id);
  if (!row) return { gone: data, drafted: (await readDraft(data, id)) !== null } as const;
  const { session } = row;
  const source = await readSource(data, id);
  const all = await allMovements(data);
  const saved = await readSavedParts(data, session.performedOn);
  return { gone: null, row, source, movements: all, parts: stepsCorrectionOf(session, all, saved.source) };
}

export type CorrectionRead = Extract<Awaited<ReturnType<typeof readCorrection>>, { readonly gone: null }>;
