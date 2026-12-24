import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { DRAFT_PAUSE, draftKeeper, forgotten, NEW_SESSION, readDraft } from "../../src/data/sessionDrafts";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import type { SqliteFile } from "../../src/storage/sqlite";
import { fill } from "../storage/made-up";
import { nodeSqlite } from "../storage/node";

let file: SqliteFile;
let data: Database;

beforeEach(async () => {
  file = await openFile(nodeSqlite());
  data = new Database(file);
});

afterEach(async () => {
  vi.useRealTimers();
  await data.close();
});

const refuse = (error: unknown) => {
  throw error;
};
const content = (n: number) => JSON.stringify({ n });

it("a draft is made by a change that the pages see, then kept without one", async () => {
  vi.useFakeTimers();
  const keeper = draftKeeper(data, NEW_SESSION, false, refuse);
  keeper.keep(content(1));
  await vi.waitFor(async () => expect(await readDraft(data, NEW_SESSION)).toBe(content(1)));
  expect(data.changes.get()).toBe(1);

  // Typed quickly: the last one only, after the pause.
  keeper.keep(content(2));
  keeper.keep(content(3));
  expect(await readDraft(data, NEW_SESSION)).toBe(content(1));
  await vi.advanceTimersByTimeAsync(DRAFT_PAUSE);
  expect(await readDraft(data, NEW_SESSION)).toBe(content(3));
  expect(data.changes.get()).toBe(1);
});

it("what waits is written at once when the page is left", async () => {
  const keeper = draftKeeper(data, NEW_SESSION, false, refuse);
  keeper.keep(content(1));
  keeper.keep(content(2));
  keeper.flush();
  await vi.waitFor(async () => expect(await readDraft(data, NEW_SESSION)).toBe(content(2)));
});

it("nothing is written after the session is saved", async () => {
  const keeper = draftKeeper(data, NEW_SESSION, false, refuse);
  keeper.keep(content(1));
  keeper.keep(content(2));
  await keeper.stop();
  await data.write(forgotten(NEW_SESSION));
  await new Promise((done) => setTimeout(done, DRAFT_PAUSE + 50));
  expect(await readDraft(data, NEW_SESSION)).toBeNull();
});

it("a failure is told, and the next change is written", async () => {
  const failed = vi.fn();
  const keeper = draftKeeper(data, NEW_SESSION, false, failed);
  keeper.keep("not JSON");
  keeper.keep(content(2));
  keeper.flush();
  await vi.waitFor(async () => expect(await readDraft(data, NEW_SESSION)).toBe(content(2)));
  expect(failed).toHaveBeenCalledOnce();
});

it("keepDraft changes the content of a draft that is there, and nothing else", async () => {
  await fill(data);
  const tables = (await file.query("select name from sqlite_schema where type = 'table' order by name")).map((t) =>
    String(t.name),
  );
  const all = async () =>
    Object.fromEntries(
      await Promise.all(tables.map(async (t) => [t, await file.query(`select * from ${t} order by rowid`)])),
    );
  const [before, changes] = [await all(), data.changes.get()];
  await data.keepDraft("absent", content(1));
  expect(await all()).toEqual(before);
  await data.keepDraft(NEW_SESSION, '{"text":"\'; delete from sessions; --"}');
  expect(await all()).toEqual({
    ...before,
    session_drafts: [{ id: NEW_SESSION, content: '{"text":"\'; delete from sessions; --"}' }],
  });
  expect(data.changes.get()).toBe(changes);
});
