import type { Movements } from "./movement";
import { type PartText, partTextContents, partTextScore, partTextTitle } from "./part-text";
import type { Session } from "./session";
import { sessionDateHeading } from "./session-date";

// Pages/Sessions/SessionSummary.cs: a session told in a line, to choose between two versions of it.

/** The date, in the format given, then each part with what it holds and its score, then the notes. */
export function sessionSummaryOf(session: Session, movements: Movements, dateFormat: string, self: PartText): string {
  const parts = session.parts
    .toSorted((a, b) => a.position - b.position)
    .map((part) =>
      [partTextTitle(self, part), ...partTextContents(self, part, movements), partTextScore(self, part, movements)]
        .filter(Boolean)
        .join(", "),
    );
  const date = sessionDateHeading(session.performedOn, dateFormat, session.performedAt);
  return [date, ...parts, session.notes].filter(Boolean).join(" · ");
}
