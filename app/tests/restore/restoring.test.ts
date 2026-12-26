import { expect, it } from "vitest";
import { Backups, KEPT } from "../../src/backup/backup";
import { newRecoveryKey, type RecoveryKey } from "../../src/backup/recovery-key";
import { catalogues } from "../../src/catalogues";
import { NEW_SESSION, runDraft } from "../../src/data/sessionDrafts";
import { type Picked, type RestoreState, restoring } from "../../src/restore/restoring";
import { Decimal } from "../../src/rules/decimal";
import { Database, remove, save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { migrations } from "../../src/storage/migrations/migrations";
import { COPY, openFile, RESTORED } from "../../src/storage/open";
import { type Sqlite, statement } from "../../src/storage/sqlite";
import {
  bodyWeights,
  bookings,
  dismissals,
  records,
  sessionDrafts,
  sessions,
  siteSwitches,
} from "../../src/storage/tables";
import { newFiles } from "../backup/node-files";
import { everything } from "../storage/held";
import { allSessions, fill, rows, siteSwitch } from "../storage/made-up";
import { newSqlite } from "../storage/node";

const key = newRecoveryKey();

/** A backup of the made-up logbook, changed or not. */
async function aBackup(change: (data: Database) => Promise<unknown> = async () => {}, known = migrations) {
  const sqlite = await newSqlite();
  const file = await openFile(sqlite, known);
  const data = new Database(file);
  await fill(data);
  await change(data);
  const { path } = await new Backups(sqlite, newFiles(), async () => data, known).make(key);
  const held = await everything(file);
  await data.close();
  return { path, held };
}

/** A phone, empty or with the made-up logbook. */
async function aPhone({ filled = false, kept }: { filled?: boolean; kept?: RecoveryKey } = {}) {
  const sqlite = await newSqlite();
  const file = await openFile(sqlite);
  const data = new Database(file);
  if (filled) await fill(data);
  const given: { sqlite: Sqlite } = { sqlite };
  const backups = new Backups(sqlite, newFiles(kept), async () => data);
  const restore = restoring(
    backups,
    { open: (name) => given.sqlite.open(name), remove: (name) => given.sqlite.remove(name) },
    async () => data,
    () => catalogues,
  );
  const states: RestoreState[] = [];
  restore.subscribe(() => states.push(restore.get()));
  const aside = async () => {
    const one = await sqlite.open(RESTORED);
    const tables = (await one.query("select name from sqlite_schema")).length;
    await one.close();
    await sqlite.remove(RESTORED);
    return tables;
  };
  return { sqlite, file, data, given, restore, states, aside, held: () => everything(file) };
}

const from = (path: string, more: Partial<Picked> = {}) => {
  const calls: string[] = [];
  const picked: Picked = {
    receivedAt: "2026-12-23T02:12:00Z",
    async file(onProgress) {
      calls.push("file");
      onProgress(1, 2);
      return path;
    },
    release: async () => void calls.push("release"),
    backups: {
      hold: async () => void calls.push("hold"),
      release: async () => void calls.push("let go"),
      goOn: async (with_) => {
        calls.push(with_ === KEPT ? "go on" : "go on with the typed key");
        return "same";
      },
    },
    ...more,
  };
  return { calls, picked };
};

const refusing = (code: string) => async (): Promise<never> => {
  throw Object.assign(new Error(code), { code });
};

const refusingFull = async (): Promise<never> => {
  throw new Error("database or disk is full (code 13 SQLITE_FULL)");
};

it("on a new phone, it goes in place by itself, then the backups go on", async () => {
  const backup = await aBackup();
  const phone = await aPhone();
  const { calls, picked } = from(backup.path);
  await phone.restore.start(picked, key);
  expect(phone.states.map((s) => (s.at === "running" ? s.step.step : s.at))).toEqual([
    "download",
    "download",
    "open",
    "place",
    "restored",
  ]);
  const state = phone.restore.get();
  expect(state).toMatchObject({ backups: "same", figures: { sessions: allSessions.size } });
  expect(calls).toEqual(["file", "hold", "go on with the typed key", "release"]);
  expect((await phone.data.all(sessions)).length).toBe(allSessions.size);
  expect(await phone.aside()).toBe(0);
});

it("leaves the bookings empty, whatever the backup and the phone held: they are of the calendar of one phone", async () => {
  const backup = await aBackup();
  const phone = await aPhone({ filled: true });
  expect(await phone.data.all(bookings)).toHaveLength(2);
  await phone.restore.start(from(backup.path).picked, key);
  await phone.restore.confirm();
  expect(phone.restore.get().at).toBe("restored");
  expect(await phone.data.all(bookings)).toEqual([]);
});

it("another key says so and changes nothing, and the next one is tried on the same file", async () => {
  const backup = await aBackup();
  const phone = await aPhone({ filled: true });
  await phone.data.write(remove(sessions, [...allSessions.values()][3]?.id ?? ""));
  const before = await phone.held();
  const { calls, picked } = from(backup.path);
  await phone.restore.start(picked, newRecoveryKey());
  expect(phone.restore.get()).toEqual({ at: "key", wrong: true });
  expect(await phone.held()).toEqual(before);
  await phone.restore.start(picked, key);
  expect(phone.restore.get().at).toBe("question");
  expect(calls).toEqual(["file"]);
  expect(await phone.held()).toEqual(before);
  phone.restore.leave();
  await expect.poll(() => calls).toEqual(["file", "release"]);
  expect(await phone.aside()).toBe(0);
  expect(await phone.held()).toEqual(before);
});

it("the phone that made it has the key; another one asks for it", async () => {
  const backup = await aBackup();
  const same = await aPhone({ kept: key });
  const { calls, picked } = from(backup.path);
  await same.restore.start(picked, KEPT);
  expect(same.restore.get().at).toBe("restored");
  expect(calls).toEqual(["file", "hold", "go on", "release"]);
  for (const other of [await aPhone(), await aPhone({ kept: newRecoveryKey() })]) {
    await other.restore.start(from(backup.path).picked, KEPT);
    expect(other.restore.get()).toEqual({ at: "key", wrong: false });
  }
});

it("over a logbook, it says what goes, and waits for the answer", async () => {
  const backup = await aBackup();
  const phone = await aPhone({ filled: true });
  const [first] = [...allSessions.values()];
  const [record] = await phone.data.all(records, "session_id is null");
  if (!first || !record) throw new Error("Nothing to add");
  const later = "2099-01-01T00:00:00.000Z";
  await phone.data.write(
    save(sessions, { ...first, id: newId(), parts: [], plannedSets: [], performedOn: "2099-01-01", isPlanned: false }),
    save(sessions, { ...first, updatedAt: later }),
    save(records, { ...record, id: newId() }),
    save(sessionDrafts, { id: NEW_SESSION, content: "{}" }),
    save(sessionDrafts, { id: runDraft(first.id), content: "{}" }),
  );
  await phone.restore.start(from(backup.path).picked, key);
  expect(phone.restore.get()).toMatchObject({
    at: "question",
    here: { sessions: allSessions.size + 1, last: "2099-01-01" },
    there: { sessions: allSessions.size },
    lost: { sessions: 1, others: 2, drafts: 1, run: true },
  });
  expect((await phone.data.all(sessions)).length).toBe(allSessions.size + 1);
  await phone.restore.confirm();
  expect(phone.restore.get().at).toBe("restored");
  expect((await phone.data.all(sessions)).length).toBe(allSessions.size);
});

it("asks also when the backup has everything", async () => {
  const backup = await aBackup();
  const phone = await aPhone();
  await phone.restore.start(from(backup.path).picked, key);
  phone.restore.leave();
  await phone.restore.start(from(backup.path).picked, key);
  expect(phone.restore.get()).toMatchObject({ at: "question", lost: null });
});

it("says what came from other applications, and asks also for a logbook without settings", async () => {
  const backup = await aBackup();
  const phone = await aPhone();
  await phone.data.write(
    save(bodyWeights, {
      id: newId(),
      weightKg: Decimal.of("70"),
      source: "withings",
      sourceAt: "2099-01-01T06:00:00.000Z",
      fatMassKg: null,
      muscleMassKg: null,
      measuredOn: "2099-01-01",
      measuredAt: null,
      createdAt: "2099-01-01T06:00:00.000Z",
      updatedAt: "2099-01-01T06:00:00.000Z",
    }),
  );
  await phone.restore.start(from(backup.path).picked, key);
  expect(phone.restore.get()).toMatchObject({
    at: "question",
    here: { sessions: 0, last: null },
    lost: { sessions: 0, others: 0, drafts: 0, run: false, received: true },
  });
});

it("a phone that fills up while the backup is migrated is not told that it is damaged", async () => {
  const backup = await aBackup();
  const phone = await aPhone();
  const open = phone.sqlite.open.bind(phone.sqlite);
  phone.sqlite.open = async (name) => {
    const file = await open(name);
    if (name === RESTORED) file.run = refusingFull;
    return file;
  };
  await phone.restore.start(from(backup.path).picked, key);
  expect(phone.restore.get()).toEqual({ at: "failed", problem: "full" });
});

it("whatever stops it, the logbook of the phone is whole", async () => {
  const backup = await aBackup();
  const later = [...migrations, ["alter table sessions add column place text"]];
  const newer = await aBackup(undefined, later);
  const phone = await aPhone({ filled: true });
  const before = await phone.held();
  const cases: [Partial<Picked>, string][] = [
    [{ file: refusing("offline") }, "network"],
    [{ file: refusing("cut") }, "network"],
    [{ file: refusing("signed-out") }, "signedOut"],
    [{ file: refusing("unavailable") }, "unavailable"],
    [{ file: refusing("gone") }, "gone"],
    [{ file: refusing("damaged") }, "damaged"],
    [{ file: refusing("no-room") }, "full"],
    [{ file: async () => newer.path }, "newer"],
    [{ file: async () => import.meta.filename }, "damaged"],
  ];
  for (const [more, problem] of cases) {
    await phone.restore.start(from(backup.path, more).picked, key);
    expect(phone.restore.get()).toEqual({ at: "failed", problem });
    expect(await phone.aside()).toBe(0);
    expect(await phone.held()).toEqual(before);
  }
});

it("a phone that is full while it is put in place keeps what it had", async () => {
  const backup = await aBackup();
  const phone = await aPhone({ filled: true });
  const before = await phone.held();
  const { picked, calls } = from(backup.path);
  await phone.restore.start(picked, key);
  const [{ page_count: pages } = {}] = await phone.file.query("pragma page_count");
  await phone.file.runAlone(statement(`pragma max_page_count = ${pages}`));
  await phone.data.write(); // nothing
  const run = phone.file.run.bind(phone.file);
  phone.file.run = (statements) =>
    run([
      ...statements,
      statement(
        "create table more as with recursive n(i) as (select 1 union all select i + 1 from n where i < 100000) select i, hex(randomblob(50)) as x from n",
      ),
    ]);
  await phone.restore.confirm();
  phone.file.run = run;
  expect(phone.restore.get()).toEqual({ at: "failed", problem: "full" });
  expect(await phone.held()).toEqual(before);
  expect(calls).toEqual(["file", "hold", "let go"]);
  expect(await phone.aside()).toBe(0);
});

it("backups that cannot go on do not undo the restore", async () => {
  const backup = await aBackup();
  const phone = await aPhone();
  await phone.restore.start(
    from(backup.path, {
      backups: { hold: async () => {}, release: async () => {}, goOn: refusing("failed") },
    }).picked,
    key,
  );
  expect(phone.restore.get()).toMatchObject({ at: "restored", backups: "off" });
  expect((await phone.data.all(sessions)).length).toBe(allSessions.size);
});

it("the copy from before a migration goes: it is of the former logbook", async () => {
  const backup = await aBackup();
  const phone = await aPhone();
  const copy = await phone.sqlite.open(COPY);
  await copy.run([statement("create table former (id text)"), statement("pragma user_version = 1")]);
  await copy.close();
  await phone.restore.start(from(backup.path).picked, key);
  const left = await phone.sqlite.open(COPY);
  expect((await left.query("select name from sqlite_schema")).length).toBe(0);
  await left.close();
});

it("one that is stopped brings nothing, and does not get in the way of the next", async () => {
  const backup = await aBackup();
  const phone = await aPhone();
  const slow = from(backup.path, {
    file: (_, signal) => new Promise((_done, fail) => signal.addEventListener("abort", () => fail(signal.reason))),
  });
  const first = phone.restore.start(slow.picked, key);
  await expect.poll(() => phone.restore.get().at).toBe("running");
  phone.restore.leave();
  expect(phone.restore.get().at).toBe("none");
  const second = phone.restore.start(from(backup.path).picked, key);
  await Promise.all([first, second]);
  expect(slow.calls).toEqual(["release"]);
  expect(phone.restore.get().at).toBe("restored");
});

it("a passage to the app that was not over is not restored; one that is over is", async () => {
  const asked = { ...siteSwitch, switchedAt: null, deletionFrom: null };
  for (const [kept, expected] of [
    [asked, []],
    [siteSwitch, [siteSwitch]],
  ] as const) {
    const backup = await aBackup((data) => data.write(save(siteSwitches, kept)));
    const phone = await aPhone();
    await phone.restore.start(from(backup.path).picked, key);
    expect(phone.restore.get().at).toBe("restored");
    expect(await phone.data.all(siteSwitches)).toEqual(expected);
  }
});

it("counts the PRs put aside since the backup, one for each press", async () => {
  const backup = await aBackup();
  const phone = await aPhone({ filled: true });
  const createdAt = "2026-12-24T10:00:00.000Z";
  const aside = [1, 3].map((reps) => save(dismissals, { ...rows.dismissals[0], id: newId(), reps, createdAt }));
  await phone.data.write(...aside);
  await phone.restore.start(from(backup.path).picked, key);
  expect(phone.restore.get()).toMatchObject({ at: "question", lost: { others: 1 } });
});
