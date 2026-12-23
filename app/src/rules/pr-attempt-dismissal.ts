import type { Decimal } from "./decimal";

// PrAttemptDismissal.cs.

/** A PR to attempt that the athlete ignored (ADR 0060), hidden until a set gives a higher estimate. One per lift and rep count. */
export interface PrAttemptDismissal {
  readonly id: string;
  readonly movementId: string;
  /** 1, 3 or 5. */
  readonly reps: number;
  /** The estimate that was ignored. */
  readonly estimateKg: Decimal;
  readonly createdAt: string;
}

export const newPrAttemptDismissal = (
  movementId: string,
  reps: number,
  estimateKg: Decimal,
  now: string,
  newId: () => string,
): PrAttemptDismissal => ({ id: newId(), movementId, reps, estimateKg, createdAt: now });

/** Ignoring again, with a higher estimate: the new one takes the place. */
export const prAttemptDismissalIgnore = (
  dismissal: PrAttemptDismissal,
  estimateKg: Decimal,
  now: string,
): PrAttemptDismissal => ({ ...dismissal, estimateKg, createdAt: now });

/**
 * The dismissals once the athlete ignored these PRs to attempt of a lift, at one rep count from its page or at all of them
 * from the list: one for each, new or in place of the former.
 */
export function prAttemptDismissalsAfter(
  dismissals: readonly PrAttemptDismissal[],
  movementId: string,
  attempts: readonly { readonly reps: number; readonly estimateKg: Decimal }[],
  now: string,
  newId: () => string,
): readonly PrAttemptDismissal[] {
  const isOf = (d: PrAttemptDismissal, reps: number) => d.movementId === movementId && d.reps === reps;
  return [
    ...dismissals.map((d) => {
      const again = attempts.find((a) => isOf(d, a.reps));
      return again ? prAttemptDismissalIgnore(d, again.estimateKg, now) : d;
    }),
    ...attempts
      .filter((a) => !dismissals.some((d) => isOf(d, a.reps)))
      .map((a) => newPrAttemptDismissal(movementId, a.reps, a.estimateKg, now, newId)),
  ];
}
