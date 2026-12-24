import { expect, it } from "vitest";
import { readMuscleReview, theSessionMap } from "../../src/data/muscles";
import { MOVEMENT_CATALOGUE_MUSCLES } from "../../src/rules/movement-catalogue-rules";
import { muscleReviewLoad } from "../../src/rules/muscle-review";
import { Database } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { sessions } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";
import { fillYears } from "./years";

// The review reads only the weeks it looks at: it must say what a reading of every session says.
it("the muscle review of the last weeks is that of every session", { timeout: 120_000 }, async () => {
  const data = new Database(await openFile(nodeSqlite()));
  await fillYears(data, { today: "2026-12-24", years: 2 });
  const all = await data.all(sessions);
  const done = all.filter((s) => !s.isPlanned).map((s) => s.performedOn);
  const first = done.toSorted()[0] ?? null;

  // The last day of the training, a day in its middle, its first weeks and a day before it.
  for (const today of ["2026-12-24", "2026-03-15", "2025-01-10", "2024-06-01"]) {
    const whole = muscleReviewLoad(first, all, await theSessionMap(data), today, MOVEMENT_CATALOGUE_MUSCLES);

    expect(await readMuscleReview(data, today), today).toStrictEqual(whole);
  }
});
