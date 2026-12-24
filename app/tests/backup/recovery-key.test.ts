import { describe, expect, it } from "vitest";
import { groupsOf, newRecoveryKey, readRecoveryKey } from "../../src/backup/recovery-key";

const symbols = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
/** Made for the tests: it opens published/001.backup. */
const known = "7Q4MX2KD9TRP0AHW6BVN3CE2";

describe("The recovery key", () => {
  it("has six groups of four characters, never the same", () => {
    const keys = Array.from({ length: 1000 }, newRecoveryKey);
    expect(new Set(keys).size).toBe(1000);
    for (const key of keys) {
      expect(groupsOf(key).join(" ")).toMatch(/^([0-9A-HJKMNP-TV-Z]{4} ){5}[0-9A-HJKMNP-TV-Z]{4}$/);
      expect(readRecoveryKey(groupsOf(key).join(" "))).toBe(key);
    }
    expect(new Set(keys.join("")).size).toBe(32);
  });

  it("is understood however it is typed", () => {
    expect(readRecoveryKey(known)).toBe(known);
    for (const typed of [
      known.toLowerCase(),
      " 7q4m-x2kd–9trp\u00a0oahw\n6bvn 3ce2 ",
      "7Q4M X2KD 9TRP OAHW 6BVN 3CE2",
    ]) {
      expect(readRecoveryKey(typed)).toBe(known);
    }
    const ones = Array.from({ length: 5000 }, newRecoveryKey).find((key) => /1.*1/.test(key)) as string;
    expect(readRecoveryKey(ones.replace("1", "I").replace("1", "l"))).toBe(ones);
  });

  it("shows any wrong character, and any two that changed places", () => {
    for (let i = 0; i < known.length; i++) {
      for (const symbol of symbols) {
        if (symbol !== known[i]) expect(readRecoveryKey(known.slice(0, i) + symbol + known.slice(i + 1))).toBeNull();
      }
      for (let j = i + 1; j < known.length; j++) {
        const swapped = [...known];
        [swapped[i], swapped[j]] = [known[j] as string, known[i] as string];
        if (known[i] !== known[j]) expect(readRecoveryKey(swapped.join(""))).toBeNull();
      }
    }
  });

  it("is refused when a character is missing, added or never used", () => {
    for (const typed of [
      "",
      known.slice(1),
      known.slice(0, -1),
      `${known}0`,
      known.replace("Q", "U"),
      "é".repeat(24),
    ]) {
      expect(readRecoveryKey(typed)).toBeNull();
    }
  });
});
