import type { Day } from "./days";
import { addDays } from "./days";
import type { Movements } from "./movement";
import { type PartText, partTextHeaviestLifts, partTextLiftName, partTextScore } from "./part-text";
import {
  type Session,
  type SessionPart,
  sessionPartCanBeWarmup,
  sessionPartLines,
  strengthPartLiftIds,
  strengthPartSetsOf,
} from "./session";
import { compareText } from "./strings";

// « À faire » of the home page of the site (Index.cshtml.cs, ToDoCard.cs and _ToDoCard.cshtml; ADR 0064 section 2).

export interface HomeToDo {
  /** The session of today, the first card: the earliest plan of today, else a done one. */
  readonly shown: Session | null;
  /** The other done sessions of today or yesterday with no rating, newest first. */
  readonly toRate: readonly Session[];
  /** The plans of a past day, newest first. */
  readonly pastPlans: readonly Session[];
}

/** `sessions` holds at least the plans up to today and the done sessions of today and yesterday. */
export function homeToDoOf(sessions: readonly Session[], today: Day): HomeToDo {
  const oldestFirst = (a: Session, b: Session) =>
    compareText(a.performedAt, b.performedAt) || compareText(a.createdAt, b.createdAt) || compareText(a.id, b.id);
  const newestFirst = (a: Session, b: Session) => compareText(b.performedOn, a.performedOn) || oldestFirst(b, a);
  const done = sessions.filter((s) => !s.isPlanned).toSorted(newestFirst);
  const unrated = done.filter((s) => s.rpe === null && s.performedOn <= today && s.performedOn >= addDays(today, -1));
  const [plan] = sessions.filter((s) => s.isPlanned && s.performedOn === today).toSorted(oldestFirst);
  const shown = plan ?? unrated.find((s) => s.performedOn === today) ?? done.find((s) => s.performedOn === today);
  return {
    shown: shown ?? null,
    toRate: unrated.filter((s) => s.id !== shown?.id),
    pastPlans: sessions.filter((s) => s.isPlanned && s.performedOn < today).toSorted(newestFirst),
  };
}

/** How many movements the card of a plan names. */
export const TO_DO_CARD_SHOWN = 3;

/**
 * The line of movements of a plan: the warm-up left out, the lifts of the Force parts first, then the other movements in
 * the order of the session, each once; the ones beyond `TO_DO_CARD_SHOWN` counted. `parts` are in order.
 */
export function toDoCardMovements(parts: readonly SessionPart[], movements: Movements) {
  const counted = parts.filter((p) => !(sessionPartCanBeWarmup(p) && p.isWarmup));
  const lifts = counted
    .filter((p) => p.type === "strength")
    .flatMap((part) =>
      strengthPartLiftIds(part)
        .filter((id) => strengthPartSetsOf(part, id).some((s) => !s.isWarmup))
        .map((id) => partTextLiftName(movements, id)),
    );
  const others = counted
    .filter((p) => p.type !== "strength")
    .flatMap((part) =>
      sessionPartLines(part)
        .filter((line) => line.some((s) => !s.isWarmup))
        .flatMap(([first]) => movements.get(first.movementId)?.name ?? []),
    );
  const names = new Map<string, string>();
  for (const name of [...lifts, ...others]) {
    if (!names.has(name.toUpperCase())) names.set(name.toUpperCase(), name);
  }
  return {
    names: [...names.values()].slice(0, TO_DO_CARD_SHOWN),
    more: Math.max(0, names.size - TO_DO_CARD_SHOWN),
  };
}

/** The result on the card of a done session: that of the first part that has one. `parts` are in order. */
export function toDoCardResult(self: PartText, parts: readonly SessionPart[], movements: Movements): string | null {
  for (const part of parts) {
    const result =
      part.type === "strength" ? partTextHeaviestLifts(self, part, movements)[0] : partTextScore(self, part, movements);
    if (result) return result;
  }
  return null;
}
