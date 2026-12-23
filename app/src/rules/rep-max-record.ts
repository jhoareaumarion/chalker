import type { Day } from "./days";
import type { Decimal } from "./decimal";

// RepMaxRecord.cs: the data.

/** The rep counts the screens offer. */
export const REP_MAX_RECORD_REP_CHOICES = [1, 3, 5] as const;

/** A rep-max result an athlete enters: lift, reps, load, day. That it is a PR is worked out, never stored. */
export interface RepMaxRecord {
  readonly id: string;
  /** A movement that is a lift. */
  readonly movementId: string;
  /** The session whose Force set made this record; null for a record entered by hand. */
  readonly sessionId: string | null;
  readonly reps: number;
  readonly loadKg: Decimal;
  readonly performedOn: Day;
  readonly note: string | null;
  /** When the notification of the evening named this record; null until then. */
  readonly notifiedAt: string | null;
  /** An instant in UTC, as Date.toISOString writes it: the last tie-breaker of the PR rules. */
  readonly createdAt: string;
  readonly updatedAt: string;
}
