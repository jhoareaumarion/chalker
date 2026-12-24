import { expect, it } from "vitest";
import { CopyError, type CopySource } from "../../src/site-copy/copy";
import { type CopyState, siteCopying } from "../../src/site-copy/copying";
import { Database, save } from "../../src/storage/database";
import { IMPORTED, openFile } from "../../src/storage/open";
import { bodyWeights, sessionDrafts, sessions } from "../../src/storage/tables";
import { fill, weight } from "../storage/made-up";
import { newSqlite } from "../storage/node";
import { copyCatalogues, exported, siteOf } from "./made-up-site";

async function copying(source: CopySource) {
  const sqlite = await newSqlite();
  const database = new Database(await openFile(sqlite));
  const given = { source };
  const copy = siteCopying(
    { read: (path, signal) => given.source.read(path, signal) },
    sqlite,
    async () => database,
    () => copyCatalogues,
  );
  const states: CopyState[] = [];
  copy.subscribe(() => states.push(copy.get()));
  const count = async () => (await database.all(sessions)).length;
  const nothingAside = async () => {
    const file = await sqlite.open(IMPORTED);
    const tables = await file.query("select name from sqlite_schema");
    await file.close();
    return tables.length === 0;
  };
  return { copy, database, states, given, count, nothingAside };
}

const withoutARecord = () => {
  const document = exported();
  document.records.splice(1, 1);
  return siteOf(document).source;
};

it("a copy that matches goes in place by itself, in steps", async () => {
  const { copy, states, count } = await copying(siteOf().source);
  await copy.start();
  expect(states.map((s) => (s.at === "running" ? s.step.step : s.at))).toEqual([
    "download",
    "check",
    "place",
    "copied",
  ]);
  expect(await count()).toBe(4);
  expect(copy.former.get()).toBe(null);
  await copy.start();
  expect(copy.former.get()?.figures.sessions).toBe(4);
});

it("one that differs waits for the athlete", async () => {
  const { copy, count, nothingAside } = await copying(withoutARecord());
  await copy.start();
  expect(copy.get().at).toBe("difference");
  expect(await count()).toBe(0);
  copy.leave();
  expect(copy.get().at).toBe("none");
  await expect.poll(nothingAside).toBe(true);
  expect(await count()).toBe(0);

  await copy.start();
  await copy.keep();
  expect(copy.get()).toMatchObject({ at: "copied", copy: { differences: [{ area: "records" }, { area: "loads" }] } });
  expect(await count()).toBe(4);
});

it("two taps are one copy, and one stopped does not get in the way of the next", async () => {
  const asked: string[] = [];
  let go = () => {};
  const slow: CopySource = {
    async *read(path) {
      asked.push(path);
      yield* siteOf().source.read(path);
      await new Promise<void>((done) => {
        go = done;
      });
    },
  };
  const { copy, given, count, nothingAside } = await copying(slow);
  const first = copy.start();
  await copy.start();
  await expect.poll(() => asked.length).toBe(1);
  copy.leave();
  given.source = siteOf().source;
  const second = copy.start();
  go();
  await Promise.all([first, second]);
  expect(copy.get().at).toBe("copied");
  expect(await count()).toBe(4);
  expect(await nothingAside()).toBe(true);
});

it("a failure keeps what is here, and says how much came", async () => {
  const { copy, database, given } = await copying(siteOf().source);
  await fill(database);
  const before = (await database.all(sessions)).length;
  given.source = {
    async *read() {
      yield new TextEncoder().encode('{"format":1,');
      throw new CopyError("unavailable");
    },
  };
  await copy.start();
  expect(copy.get()).toMatchObject({ at: "failed", problem: "unavailable" });
  given.source = {
    // biome-ignore lint/correctness/useYield: it fails before anything comes.
    async *read() {
      throw new CopyError("noLogbook");
    },
  };
  await copy.start();
  expect(copy.get()).toEqual({ at: "empty" });
  expect((await database.all(sessions)).length).toBe(before);
});

it("what is here is asked about, once", async () => {
  const { copy, database } = await copying(siteOf().source);
  expect(await copy.toAsk()).toBe(null);
  await fill(database);
  const entries = await copy.toAsk();
  expect(entries?.sessions).toBeGreaterThan(0);
  copy.accept(entries);
  expect(await copy.toAsk()).toBe(null);
  expect(await copy.toErase()).toEqual(entries); // the page that asks still says it
  await copy.start();
  expect(await copy.toAsk()).toBe(null); // nothing since
  await new Promise((resolve) => setTimeout(resolve, 5));
  const now = new Date().toISOString();
  await database.write(save(bodyWeights, { ...weight, createdAt: now, updatedAt: now }));
  expect(await copy.toAsk()).toEqual({ sessions: 0, others: 1, drafts: 0, run: false });
});

it("a session being typed is asked about, also when it is begun after the answer", async () => {
  const { copy, database } = await copying(siteOf().source);
  await copy.start();
  copy.accept(await copy.toErase());
  expect(await copy.toAsk()).toBe(null);
  await database.write(save(sessionDrafts, { id: "new", content: "{}" }));
  expect(await copy.toAsk()).toEqual({ sessions: 0, others: 0, drafts: 1, run: false });
  await copy.start();
  expect(await database.all(sessionDrafts)).toEqual([]);
});
