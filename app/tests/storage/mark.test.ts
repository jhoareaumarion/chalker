import { expect, it } from "vitest";
import { Database, remove, save } from "../../src/storage/database";
import { mark } from "../../src/storage/mark";
import { openFile } from "../../src/storage/open";
import { statement } from "../../src/storage/sqlite";
import { ATHLETE_ID, athletes, bodyWeights, movements, siteSwitches } from "../../src/storage/tables";
import { movement } from "../comparison/made-up";
import { athlete, fill, siteSwitch, weight } from "./made-up";
import { newSqlite } from "./node";

const later = () => new Promise((resolve) => setTimeout(resolve, 5));

it("The mark is null without a logbook, and then moves with each change of the athlete's", async () => {
  const file = await openFile(await newSqlite());
  const database = new Database(file);
  const now = async () => Object.values((await file.query(mark))[0] ?? {})[0];
  expect(await now()).toBeNull();

  await fill(database);
  const seen = [await now()];
  const moved = async () => {
    await later();
    const next = await now();
    const before = seen.at(-1);
    seen.push(next);
    return next !== before;
  };
  expect(await moved()).toBe(false);

  await database.write(save(bodyWeights, { ...weight, id: "another", measuredOn: "2026-01-01" }));
  expect(await moved()).toBe(true);
  await database.write(save(bodyWeights, { ...weight, id: "another", measuredOn: "2026-01-02" }));
  expect(await moved()).toBe(true);
  await database.write(remove(bodyWeights, "another"));
  expect(await moved()).toBe(true);
  await database.write(save(athletes, athlete));
  expect(await moved()).toBe(true);
  // A clock that went back by years does not hide a change.
  await file.run([statement("update body_weights set changed_at = '2020-01-01T00:00:00.000Z'")]);
  expect(await moved()).toBe(true);

  // The catalogue of the app, which an update of the app writes, is nothing to back up.
  await file.run([statement("update movements set name = name || '!' where created_by_athlete_id is null")]);
  expect(await moved()).toBe(false);
  await database.write(
    save(movements, {
      ...movement("Pull-up"),
      id: "mine",
      name: "Mon mouvement",
      nameKey: "mon mouvement",
      createdByAthleteId: ATHLETE_ID,
    }),
  );
  expect(await moved()).toBe(true);
  // The switch asks for one more backup, by itself: what goes before it does not.
  await database.write(save(siteSwitches, { ...siteSwitch, switchedAt: null, deletionFrom: null }));
  await moved();
  await database.write(save(siteSwitches, { ...siteSwitch, switchedAt: null, deletionFrom: null, first: true }));
  expect(await moved()).toBe(false);
  await database.write(save(siteSwitches, siteSwitch));
  expect(await moved()).toBe(true);
  expect(new Set(seen.slice(1)).size).toBeGreaterThan(5);
});
