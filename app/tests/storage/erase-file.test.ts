import { mkdtempSync, readFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { expect, it, vi } from "vitest";
import { eraseEverything } from "../../src/data/erase";
import { Database, save } from "../../src/storage/database";
import { erasure } from "../../src/storage/erase";
import { NAME, openFile } from "../../src/storage/open";
import type { Sqlite } from "../../src/storage/sqlite";
import { hasLogbook } from "../../src/storage/storage";
import { sessions } from "../../src/storage/tables";
import { fill } from "./made-up";
import { nodeSqlite } from "./node";

// The bytes of the file, which a test on a phone cannot read.

const phone = vi.hoisted(() => ({ sqlite: undefined as Sqlite | undefined }));
vi.mock("../../src/storage/android", () => ({
  get androidSqlite() {
    return phone.sqlite;
  },
}));

/** A logbook with a note, and whether the file holds its text. */
async function noted() {
  const folder = mkdtempSync(join(tmpdir(), "chalker-"));
  phone.sqlite = nodeSqlite(folder);
  const data = new Database(await openFile(phone.sqlite));
  await fill(data);
  const [first] = await data.all(sessions);
  if (!first) throw new Error("No session");
  await data.write(save(sessions, { ...first, notes: "genou gauche douloureux" }));
  const read = () => readFileSync(join(folder, `${NAME}.db`)).includes("genou gauche douloureux");
  expect(read()).toBe(true);
  return { data, read };
}

it("leaves no text of what was deleted in the file", async () => {
  const { data, read } = await noted();

  await eraseEverything(data, {
    eraseCopies: async () => {},
    backing: { stop: async () => async () => {}, forget: async () => {} },
    eraseBackups: false,
    forgetReminders: async () => {},
    forgetConnections: async () => {},
    signOut: async () => {},
    forgetReports: () => {},
  });

  expect(read()).toBe(false);
});

it("leaves none either after an app stopped before the file was written again", async () => {
  const { data, read } = await noted();
  await data.write(erasure);
  await data.close();
  expect(read()).toBe(true);

  expect(await hasLogbook()).toBe(false); // the app opens again

  expect(read()).toBe(false);
});
