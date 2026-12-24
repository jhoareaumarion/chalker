import { expect, it } from "vitest";
import { groupsOf, newRecoveryKey } from "../../src/backup/recovery-key";
import { keyError, summaryLines } from "../../src/restore/words";
import { Decimal } from "../../src/rules/decimal";
import { frenchNumber } from "../../src/rules/french";

it("says what is wrong with a key before anything is downloaded", () => {
  const key = newRecoveryKey();
  const typed = groupsOf(key).join(" ").toLowerCase();
  expect(keyError(typed)).toBe(null);
  expect(keyError(typed.slice(0, -5))).toBe("Il manque 4 caractères\u202f: la clé en a 24.");
  expect(keyError(typed.slice(0, -1))).toBe("Il manque 1 caractère\u202f: la clé en a 24.");
  expect(keyError(`${typed}7`)).toBe("Il y a 1 caractère de trop\u202f: la clé en a 24.");
  const other = typed.endsWith("7") ? "8" : "7";
  expect(keyError(typed.slice(0, -1) + other)).toContain("faute de frappe");
});

it("writes the number of sessions as the last screen does", () => {
  const [sessions] = summaryLines({ sessions: 1216, last: "2026-12-23" });
  expect(sessions?.value).toBe(frenchNumber(Decimal.of(1216), "N0"));
  expect(sessions?.value).not.toBe("1216");
});
