import { expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { addDays } from "../../src/rules/days";
import { readHome } from "../../src/screens/home/readHome";
import { Database, save } from "../../src/storage/database";
import { openFile } from "../../src/storage/open";
import { nights, records, sessions } from "../../src/storage/tables";
import { record, session, set, strength } from "../comparison/made-up";
import { nights as watchNights } from "../rules/watch-data";
import { nodeSqlite } from "../storage/node";

// The reading of Accueil, on a real database.

const TODAY = "2026-12-24";

async function empty() {
  const data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, `${TODAY}T08:00:00.000Z`);
  return data;
}

it("has, on an empty database, nothing to do, no « Forme » and the empty tiles", async () => {
  const home = await readHome(await empty(), TODAY);

  expect(home).toMatchObject({ completed: [], offers: 0, forme: null, force: null });
  expect(home.toDo).toEqual({ shown: null, toRate: [], pastPlans: [] });
  expect(home.skills).toMatchObject({ achieved: 0, best: null });
  expect(home.muscles).toMatchObject({ hasSessions: false, priority: null });
});

it("reads the cards, the tiles and the record from what the database holds", async () => {
  const data = await empty();
  const ids = await data.movements();
  const lift = [...ids.values()].find((m) => m.name === "Back squat");
  if (!lift) throw new Error("no Back squat");
  const squat = (load: string) => strength([{ ...set("Back squat", 5, load), movementId: lift.id }]);
  const old = session(addDays(TODAY, -400), [squat("120")]);
  const today = session(TODAY, [squat("80")], { isPlanned: true });
  await data.write(
    save(sessions, old),
    save(sessions, today),
    save(records, { ...record("Back squat", 5, "100", addDays(TODAY, -500)), movementId: lift.id }),
    save(nights, watchNights(0, 1)[0] as ReturnType<typeof watchNights>[number]),
  );

  const home = await readHome(data, TODAY);

  expect(home.toDo.shown?.id).toBe(today.id);
  // The set of a year ago is heavier than the record.
  expect(home.offers).toBe(1);
  expect(home.forme).toMatchObject({ watch: true });
  expect(home.force).toMatchObject({ lift: "Back squat", strength: { kind: "latest", reps: 5 } });
  expect(home.muscles.hasSessions).toBe(true);
});
