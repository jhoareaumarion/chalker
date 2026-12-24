import { beforeEach, expect, it, vi } from "vitest";
import { newAthlete } from "../../src/rules/athlete";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import type { Sqlite } from "../../src/storage/sqlite";
import { achievements, athletes, sessionDrafts, sessions } from "../../src/storage/tables";
import { session } from "../comparison/made-up";
import { nodeSqlite } from "./node";

// Whether a phone holds a logbook: the first arrival is for the one that holds nothing of the athlete's.

const phone = vi.hoisted(() => ({ sqlite: undefined as Sqlite | undefined }));
vi.mock("../../src/storage/android", () => ({
  get androidSqlite() {
    return phone.sqlite;
  },
}));

beforeEach(() => {
  phone.sqlite = nodeSqlite();
  vi.resetModules(); // the database is opened once
});

const hasLogbook = async () => (await import("../../src/storage/storage")).hasLogbook();

it("has none on a new phone, though the movements of the seed are there", async () => {
  expect(await hasLogbook()).toBe(false);
});

const when = "2026-12-01T10:00:00.000Z";
const held: Record<string, (data: Database) => Promise<void>> = {
  settings: (data) => data.write(save(athletes, newAthlete())),
  "a session": (data) => data.write(save(sessions, session("2026-12-01", []))),
  "a skill": (data) =>
    data.write(
      save(achievements, {
        id: "a",
        skillKey: "single-under",
        level: 1,
        achievedOn: "2026-12-01",
        note: null,
        createdAt: when,
        updatedAt: when,
      }),
    ),
  "a session being typed": (data) => data.write(save(sessionDrafts, { id: "new", content: "{}" })),
};

it.each(Object.keys(held))("has one with %s alone", async (what) => {
  const data = new Database(await openFile(phone.sqlite as Sqlite));
  await held[what]?.(data);
  await data.close();
  expect(await hasLogbook()).toBe(true);
});
