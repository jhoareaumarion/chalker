import { type CountedDuration, sessionLoadMinutes } from "./session-load";

// DurationCard.cs: the card of the duration of a session, under its rating.

export interface DurationCard {
  /** The duration that counts, from `sessionLoadCounted`; null when the session has none. */
  readonly counted: CountedDuration | null;
  /** The duration of the linked workout; null when none is linked. */
  readonly watchSeconds: number | null;
}

/** The whole minutes that count, as the load multiplies them. */
export const durationCardMinutes = (card: DurationCard): number | null =>
  sessionLoadMinutes(card.counted?.seconds ?? null);

/** The minutes of the watch, offered under a typed duration that differs from them, never imposed. */
export function durationCardOfferedMinutes(card: DurationCard): number | null {
  const watch = sessionLoadMinutes(card.watchSeconds);
  return card.counted?.origin === "typed" && watch !== durationCardMinutes(card) ? watch : null;
}

/** The watch is named under the title: the duration shown, or the one offered, is its own. */
export const durationCardNamesWatch = (card: DurationCard): boolean =>
  card.counted?.origin === "watch" || durationCardOfferedMinutes(card) !== null;
