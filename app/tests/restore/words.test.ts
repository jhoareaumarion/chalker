import { expect, it } from "vitest";
import { groupsOf, newRecoveryKey } from "../../src/backup/recovery-key";
import { keyError } from "../../src/restore/words";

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
