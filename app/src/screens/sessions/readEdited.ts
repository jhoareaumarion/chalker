import { allMovements } from "../../data/shared";
import { partTextNames, partTextType } from "../../rules/part-text";
import { sessionDateHeading } from "../../rules/session-date";
import { sessionSummaryOf } from "../../rules/session-summary";
import type { Database } from "../../storage/database";
import { records } from "../../storage/tables";
import { correctTexts } from "../correct/words";
import { rowsOf } from "./readSessions";
import { partWords } from "./words";

/** What the pages that change a session in one tap read; `gone` when there is none with this id. */
export async function readEdited(data: Database, id: string) {
  const [row] = await rowsOf(data, "id = ?", id);
  if (!row) return { gone: true } as const;
  const { session } = row;
  const movements = await allMovements(data);
  const format = correctTexts("Date.WithWeekday");
  return {
    gone: false,
    data,
    row,
    /** How many PRs came from it: its deletion takes them (ADR 0045). */
    records: (await data.all(records, "session_id = ?", id)).length,
    /** « Jeudi 3 décembre 2026 · 18:30 ». */
    heading: sessionDateHeading(session.performedOn, format, session.performedAt),
    names: partTextNames(
      partWords,
      session.plannedSkills,
      session.plannedLifts.flatMap((lift) => movements.get(lift)?.name ?? []),
      session.parts,
      (part) => partTextType(partWords, part),
    ),
    /** « Modifié entre-temps » tells it. */
    summary: sessionSummaryOf(session, movements, format, partWords),
  } as const;
}

export type EditedRead = Extract<Awaited<ReturnType<typeof readEdited>>, { readonly gone: false }>;
