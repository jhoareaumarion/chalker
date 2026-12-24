import { beforeEach, expect, it } from "vitest";
import { newAthlete } from "../../src/rules/athlete";
import { addDays } from "../../src/rules/days";
import { readAttempts, readBoard, readLift, readLifts, readProgress } from "../../src/screens/prs/readers";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { athletes, movements, records, sessions } from "../../src/storage/tables";
import { movement, record, session, set, strength } from "../comparison/made-up";
import { nodeSqlite } from "../storage/node";

// The queries of the pages of « Haltéro », on a real database.

const TODAY = "2026-12-21";
const before = (days: number) => addDays(TODAY, -days);
const squat = movement("Back squat");
const deadlift = movement("Deadlift");

let data: Database;

/** A Force session of one set; the ids of made-up.ts are unique. */
const done = (days: number, lift: string, reps: number, kg: number) =>
  session(before(days), [strength([set(lift, reps, kg)])]);

beforeEach(async () => {
  data = new Database(await openFile(nodeSqlite()));
  await data.write(
    save(movements, squat),
    save(movements, deadlift),
    save(records, record("Back squat", 1, 100, before(200))),
    // Old, and trained three times since, more than 12 weeks ago: to retest.
    save(records, record("Deadlift", 1, 150, before(400))),
    ...[300, 250, 200].map((days) => save(sessions, done(days, "Deadlift", 1, 100))),
    save(sessions, done(2, "Back squat", 5, 100)),
  );
});

it("the board and the page of a lift read the PRs to attempt of the last weeks", async () => {
  const board = await readBoard(data, TODAY);
  expect(board.groups.map((g) => g.family)).toEqual(["squat", "deadlift"]);
  expect(board.groups[0]?.rows[0]?.attempts.map((a) => a.estimateKg.toString())).toEqual(["115"]);
  expect(board.showsProgress).toBe(true);
  expect((await readLift(data, squat.id, "1", TODAY))?.attempt?.estimateKg.toString()).toBe("115");
  expect(await readLift(data, "nothing", "1", TODAY)).toBeNull();
});

it("« PR à tenter » reads what was trained over the years for the lifts to retest", async () => {
  const page = await readAttempts(data, TODAY);
  expect(page.cards.map((c) => c.name)).toEqual(["Back squat"]);
  expect(page.retests.map((r) => r.name)).toEqual(["Deadlift"]);
});

it("there is no « Progrès » for an athlete who hid their weight", async () => {
  expect(await readProgress(data)).toEqual({ cards: [], days: [], curve: [] });
  await data.write(save(athletes, { ...newAthlete(), showsWeightWithPrs: false }));
  expect(await readProgress(data)).toBeNull();
  expect((await readLifts(data)).showsProgress).toBe(false);
});
