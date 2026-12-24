import { expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { newAthlete } from "../../src/rules/athlete";
import { newMovementCatalogue, type SeedMovement } from "../../src/rules/movement-catalogue";
import { newSessionRecord } from "../../src/rules/new-session";
import { newPartForm } from "../../src/rules/session-form";
import { Database, save } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { openFile } from "../../src/storage/open";
import { ATHLETE_ID, movements, sessions } from "../../src/storage/tables";
import { nodeSqlite } from "../storage/node";

// A movement added in the app, then brought by the catalogue of a later version.

const NOW = "2026-12-24T17:30:00.000Z";
const LATER = "2027-03-01T08:00:00.000Z";

async function logged() {
  const data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, NOW);
  const { recorded } = newSessionRecord(
    {
      performed: "2026-12-24T18:00",
      notes: "",
      rpe: null,
      parts: [
        newPartForm({ type: "amrap", durationMin: "12", rounds: "5", movements: ["new:Tyre flip"], reps: ["5"] }),
      ],
    },
    {
      movements: new Map((await data.all(movements)).map((m) => [m.id, m])),
      catalogue: catalogues.movements,
      benchmarks: catalogues.benchmarks,
      athlete: newAthlete(),
      athleteId: ATHLETE_ID,
      records: [],
    },
    NOW,
    "2026-12-24T18:30:00",
    newId,
  );
  const added = recorded?.movements[0];
  if (!added) throw new Error("No movement added");
  await data.write(save(movements, added), save(sessions, recorded.session));
  return { data, added, session: recorded.session };
}

/** The catalogue of a later version, which has it. */
function later(isLift: boolean) {
  const like = catalogues.movements.all.find((m) => m.isLift === isLift && !m.isRest) as SeedMovement;
  return newMovementCatalogue([
    ...catalogues.movements.all,
    { ...like, name: "Tyre Flip", ladder: null, rung: null, variantOf: null },
  ]);
}

it.each([
  ["as the same kind, it is completed", false, LATER],
  // As on the site: a lift and another movement are never the same one.
  ["as a lift, it is left as it is", true, null],
])("brought %s: one movement, and the session keeps it", async (_, isLift, completedAt) => {
  const { data, added, session } = await logged();
  await data.addSeed(later(isLift), catalogues.aliases, LATER);
  expect(await data.all(movements, "name_key = 'tyre flip'")).toEqual([{ ...added, completedAt }]);
  expect((await data.find(sessions, session.id))?.parts[0]?.movements[0]?.movementId).toBe(added.id);
  await data.close();
});
