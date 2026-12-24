import { readFileSync } from "node:fs";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { catalogues } from "../../src/catalogues";
import { beginLogbook, declaredSkills, maxError, START_LIFTS, START_SKILLS } from "../../src/data/start";
import { newAthlete } from "../../src/rules/athlete";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { achievements, records } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";

// What the first arrival writes, on a real database.

const TODAY = "2026-12-24";
const NOW = "2026-12-24T11:00:00.000Z";

const keys = (...ticked: string[]) =>
  declaredSkills(ticked, [], TODAY, NOW)
    .map((a) => a.skillKey)
    .sort();

describe("the skills ticked", () => {
  it("bring what leads to them, as the mockup counts them", () => {
    const mockup = readFileSync("../docs/ui-design/mockups/arrivee.html", "utf8");
    const drawn = [...mockup.matchAll(/value="([a-z-]+)" data-with="([^"]+)"/g)];
    expect(drawn.map(([, key]) => key)).toEqual([...START_SKILLS]);
    for (const [, key, brought] of drawn) expect(keys(key ?? "")).toEqual(brought?.split(" "));
  });

  it("are never removed by another one that leads to them, in any order", () => {
    const both = keys("strict-pull-up", "bar-muscle-up", "ring-muscle-up");
    expect(keys("ring-muscle-up", "bar-muscle-up", "strict-pull-up")).toEqual(both);
    expect(both).toContain("strict-pull-up");
    expect(new Set(both).size).toBe(both.length);
  });
});

describe("the maxes", () => {
  it("are checked as a record of one rep", () => {
    expect(maxError("", TODAY)).toBeNull();
    expect(maxError("97,5", TODAY)).toBeNull();
    expect(maxError("abc", TODAY)).toBe("loadNotANumber");
    expect(maxError("600", TODAY)).toBe("loadOutOfRange");
  });
});

describe("the logbook begun", () => {
  let data: Database;

  beforeEach(async () => {
    data = new Database(await openFile(nodeSqlite()));
    await data.addSeed(catalogues.movements, catalogues.aliases, "2026-01-01T00:00:00.000Z");
  });

  it("holds the sex, the skills and a 1RM for each load, written at once", async () => {
    const write = vi.spyOn(data, "write");
    const maxes = { "Back squat": "105", Snatch: "62,5", Clean: " " };
    const begun = await beginLogbook(data, { sex: "women", skills: ["double-under"], maxes }, TODAY, NOW);
    expect(begun).toEqual({ skills: 2, maxes: 2 });
    expect(write).toHaveBeenCalledTimes(1);
    expect(await data.athlete()).toEqual({ ...newAthlete(), sex: "women" });
    expect((await data.all(achievements)).map((a) => [a.skillKey, a.achievedOn])).toEqual(
      expect.arrayContaining([
        ["single-under", TODAY],
        ["double-under", TODAY],
      ]),
    );
    const names = await data.movements();
    const written = await data.all(records);
    expect(written.map((r) => [names.get(r.movementId)?.name, r.reps, String(r.loadKg), r.performedOn]).sort()).toEqual(
      [
        ["Back squat", 1, "105", TODAY],
        ["Snatch", 1, "62.5", TODAY],
      ],
    );
  });

  it("finds each of the six lifts in the catalogue", async () => {
    const maxes = Object.fromEntries(START_LIFTS.map((lift) => [lift, "50"]));
    expect(await beginLogbook(data, { sex: "men", skills: [], maxes }, TODAY, NOW)).toEqual({ skills: 0, maxes: 6 });
  });
});
