// The key that opens the backups of an athlete: six groups of four characters, given to them alone. 23 characters are
// random, 115 bits, and the last one is worked out from them, so that a typing error is seen at once.

/** Without I, L, O and U: what is typed in their place is understood below. Their number is a power of two. */
const symbols = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
export const LENGTH = 24;

declare const checked: unique symbol;
/** A key as the backups take it: 24 capital letters and digits, whose last one is right. */
export type RecoveryKey = string & { readonly [checked]: true };

/**
 * The last character. Each place weighs a different power of two in the field of 32 elements (x^5 + x^2 + 1), so one
 * wrong character, or two that changed places, always give another one. Any other mistake does 31 times out of 32.
 */
function lastOf(others: readonly number[]): number {
  let sum = 0;
  for (const value of others) {
    sum = (sum ^ value) << 1;
    if (sum > 31) sum ^= 0b100101;
  }
  return sum;
}

export function newRecoveryKey(): RecoveryKey {
  const values = Array.from(crypto.getRandomValues(new Uint8Array(LENGTH - 1)), (byte) => byte % 32);
  return [...values, lastOf(values)].map((value) => symbols[value]).join("") as RecoveryKey;
}

/** What was typed, a key or a part of one, whatever its capitals, spaces and dashes. */
export const typedSymbols = (typed: string): string =>
  typed
    .toUpperCase()
    .replace(/[\s\p{Pd}]/gu, "")
    .replace(/O/g, "0")
    .replace(/[IL]/g, "1");

/** The key that was typed, or null when it holds a typing error. */
export function readRecoveryKey(typed: string): RecoveryKey | null {
  const key = typedSymbols(typed);
  const values = Array.from(key, (symbol) => symbols.indexOf(symbol));
  if (values.length !== LENGTH || values.includes(-1)) return null;
  return values.pop() === lastOf(values) ? (key as RecoveryKey) : null;
}

/** As it is shown: K7QM 4TRP... */
export const groupsOf = (key: RecoveryKey): readonly string[] => key.match(/.{4}/g) ?? [];
