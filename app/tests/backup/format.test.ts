import { mkdtempSync, readFileSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { DatabaseSync } from "node:sqlite";
import { fileURLToPath } from "node:url";
import { expect, it } from "vitest";
import { type BackupError, Backups } from "../../src/backup/backup";
import { type RecoveryKey, readRecoveryKey } from "../../src/backup/recovery-key";
import { NAME, RESTORED } from "../../src/storage/open";
import { everything } from "../storage/held";
import { nodeSqlite } from "../storage/node";
import published from "../storage/published/001.sql?raw";
import { newFiles } from "./node-files";

// published/001.backup was made by BackupFile.java from storage/published/001.sql, and is never made again: a backup
// stays readable by every later version (docs/reference/backup-file.md). It is read here without Java.

const path = fileURLToPath(new URL("./published/001.backup", import.meta.url));
const key = readRecoveryKey("7Q4M X2KD 9TRP 0AHW 6BVN 3CE2") as RecoveryKey;

const reader = () => {
  const sqlite = nodeSqlite();
  const data = () => Promise.reject(new Error("The database in use is not needed"));
  return { sqlite, backups: new Backups(sqlite, newFiles(), data) };
};

it("the first published backup is read, at the newest version of the database", async () => {
  const { sqlite, backups } = reader();
  await (await backups.open(path, key)).close();

  const folder = mkdtempSync(join(tmpdir(), "chalker-"));
  const same = new DatabaseSync(join(folder, `${NAME}.db`), { enableForeignKeyConstraints: false });
  same.exec(`begin; ${published} commit;`);
  same.close();
  const [one, other] = [await sqlite.open(RESTORED), await nodeSqlite(folder).open(NAME)];
  expect((await everything(one)).rows).toEqual((await everything(other)).rows);
  await one.close();
  await other.close();
});

it("a damaged, cut or other file says so", async () => {
  const file = readFileSync(path);
  const damaged = Buffer.from(file);
  damaged[5000] = (damaged[5000] ?? 0) ^ 1;
  const problemOf = async (bytes: Uint8Array) => {
    const other = join(mkdtempSync(join(tmpdir(), "chalker-")), "one.backup");
    writeFileSync(other, bytes);
    const { sqlite, backups } = reader();
    const problem = await backups.open(other, key).then(
      () => "none",
      (error: BackupError) => error.problem,
    );
    if (problem !== "none") {
      const left = await sqlite.open(RESTORED);
      expect(await left.query("select name from sqlite_schema")).toEqual([]);
      await left.close();
    }
    return problem;
  };
  expect(await problemOf(file)).toBe("none");
  expect(await problemOf(damaged)).toBe("damaged");
  expect(await problemOf(file.subarray(0, -1))).toBe("damaged");
  expect(await problemOf(Buffer.from("SQLite format 3"))).toBe("not-a-backup");
});
