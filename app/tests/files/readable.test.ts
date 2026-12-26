import { expect, it } from "vitest";
import { runDraft } from "../../src/data/sessionDrafts";
import { readableCopy } from "../../src/files/readable";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes, sessionDrafts } from "../../src/storage/tables";
import { allSessions, fill } from "../storage/made-up";
import { newSqlite } from "../storage/node";

/** The tables that the copy holds, with those of a session inside it. */
const held = [
  "athletes",
  "movements",
  "sessions",
  "session_parts",
  "strength_sets",
  "part_movements",
  "part_movement_quantities",
  "planned_sets",
  "session_feelings",
  "rep_max_records",
  "pr_attempt_dismissals",
  "skill_achievements",
  "body_weights",
  "workouts",
  "nights",
  "wearable_records",
];
/** Typing and runs under way, what the copy of the site was checked with, the passage to the app, where the reading of each brand is, the classes booked on this phone, and the marks of what was deleted. */
const leftOut = ["session_drafts", "site_copies", "site_switches", "brand_readings", "bookings", "deletions"];

async function filled() {
  const data = new Database(await openFile(await newSqlite()));
  await fill(data);
  return data;
}

const read = async (data: Database) =>
  JSON.parse((await readableCopy(data, "2026-12-24T11:00:00.000Z")).join("")) as Record<string, never[]>;

it("says of every table whether it is in the copy", async () => {
  const data = await filled();
  const tables = await data.query("select name from sqlite_schema where type = 'table'");
  expect(tables.map(({ name }) => String(name)).toSorted()).toEqual([...held, ...leftOut].toSorted());
});

it("holds the whole logbook, with numbers as numbers, and nothing that is being typed or run", async () => {
  const data = await filled();
  const [first] = [...allSessions.keys()];
  await data.write(
    save(athletes, await data.athlete()),
    save(sessionDrafts, { id: runDraft(String(first)), content: '{"secret":"half-done"}' }),
  );
  const copy = await read(data);
  expect(Object.keys(copy)).toEqual([
    "format",
    "version",
    "exportedAt",
    "athlete",
    "movements",
    "sessions",
    "sessionFeelings",
    "records",
    "prAttemptDismissals",
    "skillAchievements",
    "bodyWeights",
    "workouts",
    "nights",
    "watchData",
  ]);
  const count = async (table: string) => data.count(table);
  expect(copy.sessions).toHaveLength(await count("sessions"));
  expect(copy.records).toHaveLength(await count("rep_max_records"));
  expect(copy.sessionFeelings).toHaveLength(await count("session_feelings"));
  // 0 stays 0, and a question left out stays null.
  expect(copy.sessionFeelings).toContainEqual(expect.objectContaining({ fatigue: 0, soreness: null }));
  expect(copy.watchData).toHaveLength(await count("wearable_records"));
  expect(copy.movements).toHaveLength(await count("movements"));
  expect(typeof (copy.athlete as unknown as { defaultBoxCm: unknown }).defaultBoxCm).toBe("number");
  expect(typeof (copy.records as unknown as { loadKg: unknown }[])[0]?.loadKg).toBe("number");
  expect(typeof (copy.watchData as unknown as { data: unknown }[])[0]?.data).toBe("object");
  expect(JSON.stringify(copy)).not.toContain("half-done");
});

it("is readable without anything in it", async () => {
  const data = new Database(await openFile(await newSqlite()));
  const copy = await read(data);
  expect(copy.sessions).toEqual([]);
  expect(copy.watchData).toEqual([]);
});

it("is read again when something changes meanwhile", async () => {
  const data = await filled();
  const all = data.all.bind(data);
  let changed = false;
  data.all = (async (...given: Parameters<typeof all>) => {
    const found = await all(...given);
    if (!changed) {
      changed = true;
      await data.write(save(athletes, { ...(await data.athlete()), weeklyTarget: 7 }));
    }
    return found;
  }) as typeof data.all;
  const copy = await read(data);
  expect((copy.athlete as unknown as { weeklyTarget: number }).weeklyTarget).toBe(7);
});
