import { expect, it } from "vitest";
import { Backups } from "../../src/backup/backup";
import { newRecoveryKey } from "../../src/backup/recovery-key";
import { catalogues } from "../../src/catalogues";
import {
  type Backing,
  BackupsKeptError,
  type Erasing,
  eraseEverything,
  KeyKeptError,
  readErasure,
  StillSignedInError,
  UnknownErasureError,
} from "../../src/data/erase";
import { Database, save } from "../../src/storage/database";
import { erasedRows } from "../../src/storage/erase";
import { COPY, IMPORTED, NAME, openFile, RESTORED, SNAPSHOT } from "../../src/storage/open";
import { type Sqlite, type SqliteFile, statement } from "../../src/storage/sqlite";
import { achievements } from "../../src/storage/tables";
import { newFiles } from "../backup/node-files";
import { allSessions, fill, rows as made, someMovements } from "./made-up";
import { newSqlite } from "./node";

// Erasing everything (#1112): all of it or nothing, and nothing comes back when the app is opened again. Also run on a
// phone (vite.phone-tests.config.ts).

const now = "2026-12-24T10:00:00.000Z";

async function opened(sqlite: Sqlite, change: (file: SqliteFile) => SqliteFile = (file) => file) {
  const file = await openFile(sqlite);
  return { file, data: new Database(change(file)) };
}

async function begun(change?: (file: SqliteFile) => SqliteFile) {
  const sqlite = await newSqlite();
  const { file, data } = await opened(sqlite, change);
  await fill(data);
  await data.addSeed(catalogues.movements, catalogues.aliases, now);
  const backups = new Backups(sqlite, newFiles(), async () => data);
  /** The phone, signed in to the homelab. */
  const phone = { signedIn: true, refuses: false, forgotten: false, deaf: false };
  const signOut = async () => {
    if (phone.refuses) throw new Error("No");
    phone.signedIn = false;
  };
  const forgetReminders = async () => {
    phone.forgotten = true;
    if (phone.deaf) throw new Error("No");
  };
  /** Those that the homelab has, and what makes them. */
  const homelab = { on: true, made: 2, key: true, refuses: false, keepsKey: false };
  const backing: Backing = {
    async stop(erase) {
      if (erase && homelab.refuses) throw new Error("Offline");
      if (erase) homelab.made = 0;
      homelab.on = false;
      return async () => {
        homelab.on = true;
      };
    },
    async forget() {
      if (homelab.keepsKey) throw new Error("No");
      homelab.key = false;
    },
  };
  const erasing = {
    eraseCopies: () => backups.eraseCopies(),
    backing,
    eraseBackups: false,
    forgetReminders,
    forgetConnections: async () => {},
    signOut,
    forgetReports: () => {},
  };
  const erase = (more: Partial<Erasing> = {}) => eraseEverything(data, { ...erasing, ...more }, now);
  return { sqlite, file, data, backups, phone, homelab, erase };
}

const tables = erasedRows.map(({ table }) => table);

const rows = async (data: Database) => {
  const counts: Record<string, number> = {};
  for (const table of tables) counts[table] = await data.count(table);
  return counts;
};

const names = async (data: Database) => [...(await data.movements()).values()].map(({ name }) => name).sort();

const rejects = (work: Promise<unknown>) => expect(work).rejects.toThrow();

it("says what becomes of every table of the migrations", async () => {
  const { file } = await begun();
  const found = await file.query(
    // The last one is Android's own.
    "select name from sqlite_schema where type = 'table' and name not like 'sqlite_%' and name <> 'android_metadata'",
  );
  // A table that is not here: decide in src/storage/erase.ts whether it is the athlete's.
  expect(found.map(({ name }) => String(name)).sort()).toEqual([...tables].sort());
});

it("counts what goes", async () => {
  const { data } = await begun();
  const [level] = made.achievements;
  // Of the two skills, one is achieved: the made-up one is only started.
  await data.write(save(achievements, { ...level, id: "full", skillKey: "single-under", level: 1000 }));
  expect(await readErasure(data)).toEqual({
    sessions: allSessions.size,
    records: 2,
    skills: 1,
    workouts: 2,
    nights: 2,
    movements: someMovements.filter(({ createdByAthleteId }) => createdByAthleteId !== null).length,
    drafts: { typed: true, run: false },
  });
});

it("leaves only the catalogue, also once the app is opened again", async () => {
  const fresh = (await opened(await newSqlite())).data;
  await fresh.addSeed(catalogues.movements, catalogues.aliases, now);
  const expected = { rows: await rows(fresh), names: await names(fresh) };
  await fresh.close();

  const { sqlite, data, erase } = await begun();
  expect(Object.values(await rows(data)).filter((count) => count === 0)).toEqual([]);
  await erase();
  await data.close();
  const again = (await opened(sqlite)).data;

  expect(await rows(again)).toEqual(expected.rows);
  expect(await names(again)).toEqual(expected.names);
});

it("removes the copies, so that a lost database is not filled from one", async () => {
  const { sqlite, data, erase } = await begun();
  for (const name of [COPY, SNAPSHOT, RESTORED, IMPORTED]) {
    const made = await sqlite.open(name);
    await made.close();
    await sqlite.remove(name);
    await data.copyTo(made.path);
  }

  await erase();

  for (const name of [COPY, SNAPSHOT, RESTORED, IMPORTED]) {
    const file = await sqlite.open(name);
    // Made again by opening it: nothing was there.
    expect(Number((await file.query("pragma user_version"))[0]?.user_version)).toBe(0);
    await file.close();
    await sqlite.remove(name);
  }
  await data.close();
  await sqlite.remove(NAME);
  expect(await (await opened(sqlite)).data.count("sessions")).toBe(0);
});

it("removes the backup file", async () => {
  const { backups, erase } = await begun();
  const key = newRecoveryKey();
  const { path } = await backups.make(key);
  await (await backups.open(path, key)).close();
  await backups.discard();

  await erase();

  await rejects(backups.open(path, key));
});

it("writes the file again, without the pages that were emptied", async () => {
  const { file, data, erase } = await begun();
  await erase();
  const [row] = await file.query("pragma freelist_count");
  expect(Number(row?.freelist_count)).toBe(0);
  await data.compact(); // its error is not shown by the erasing
});

/** A trigger that stops the last statements of the erasing. */
const refuse = statement("create trigger refuse before delete on athletes begin select raise(abort, 'no room'); end");

it("erases nothing when the database refuses one statement", async () => {
  const { file, data, phone, homelab, erase } = await begun();
  const before = await rows(data);
  await file.run([refuse]);

  await rejects(erase());
  expect(homelab).toMatchObject({ on: true, key: true });

  expect(await rows(data)).toEqual(before);
  expect(phone.signedIn).toBe(true);
});

it("erases nothing of the database when a copy cannot be removed", async () => {
  const { data, phone, homelab, erase } = await begun();
  const before = await rows(data);

  await rejects(erase({ eraseCopies: () => Promise.reject(new Error("No")) }));
  expect(homelab).toMatchObject({ on: true, key: true });

  expect(await rows(data)).toEqual(before);
  expect(phone.signedIn).toBe(true);
});

it("has the phone forget its reminders, and is done all the same when that fails", async () => {
  const { data, phone, erase } = await begun();
  phone.deaf = true;

  await erase();

  expect(phone.forgotten).toBe(true);
  expect(phone.signedIn).toBe(false);
  expect(await data.count("sessions")).toBe(0);
});

it("stops the backups and forgets their key; those that were made stay, or go when asked", async () => {
  const { homelab, erase } = await begun();
  await erase();
  expect(homelab).toMatchObject({ on: false, key: false, made: 2 });
  await erase({ eraseBackups: true });
  expect(homelab.made).toBe(0);
});

it("erases nothing of the phone when the backups cannot be deleted", async () => {
  const { data, phone, homelab, erase } = await begun();
  const before = await rows(data);
  homelab.refuses = true;
  await expect(erase({ eraseBackups: true })).rejects.toThrow(BackupsKeptError);
  expect(await rows(data)).toEqual(before);
  expect(homelab).toMatchObject({ on: true, key: true, made: 2 });
  expect(phone.signedIn).toBe(true);
});

it("is not done while the phone has the recovery key, and signs out all the same", async () => {
  const { data, phone, homelab, erase } = await begun();
  homelab.keepsKey = true;
  await expect(erase()).rejects.toThrow(KeyKeptError);
  expect(await data.count("sessions")).toBe(0);
  expect(phone.signedIn).toBe(false);
  homelab.keepsKey = false;
  await erase();
  expect(homelab.key).toBe(false);
});

it("signs out, and is not done while the phone is still signed in", async () => {
  const { data, phone, erase } = await begun();
  phone.refuses = true;
  await expect(erase()).rejects.toThrow(StillSignedInError);
  expect(await data.count("sessions")).toBe(0);
  expect((await names(data)).length).toBeGreaterThan(0); // the catalogue is back all the same

  phone.refuses = false;
  await erase();
  expect(phone.signedIn).toBe(false);
});

it("is not done while the phone has an access to a brand, and signs out all the same", async () => {
  const { data, phone, erase } = await begun();
  await expect(erase({ forgetConnections: () => Promise.reject(new Error("No")) })).rejects.toThrow(StillSignedInError);
  expect(await data.count("sessions")).toBe(0);
  expect(phone.signedIn).toBe(false);
});

/** The write is made, then said to have failed. */
const lost = { run: false, query: false };
const unsure = (file: SqliteFile): SqliteFile => ({
  ...file,
  query: async (sql, values) => {
    if (lost.query) throw new Error("No answer");
    return file.query(sql, values);
  },
  run: async (statements) => {
    await file.run(statements);
    if (lost.run) throw new Error("No answer");
  },
});

it("is done when the write fails after its commit", async () => {
  const { data, phone, erase } = await begun(unsure);
  lost.run = true;
  try {
    await erase();
  } finally {
    lost.run = false;
  }
  expect(await data.count("sessions")).toBe(0);
  expect(phone.signedIn).toBe(false);
});

it("says that it does not know when the database answers no more", async () => {
  const { erase } = await begun(unsure);
  lost.run = true;
  lost.query = true;
  try {
    await expect(erase()).rejects.toThrow(UnknownErasureError);
  } finally {
    lost.run = false;
    lost.query = false;
  }
});
