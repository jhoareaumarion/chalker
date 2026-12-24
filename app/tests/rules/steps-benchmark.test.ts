import { expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { newAthlete } from "../../src/rules/athlete";
import { benchmarkStepsOf } from "../../src/rules/benchmark-pages";
import { movementChoicesFind, newMovementChoices } from "../../src/rules/movement-choices";
import type { Sex } from "../../src/rules/sex";
import { stepsBenchmarkChanges } from "../../src/rules/steps-benchmark";
import { Database } from "../../src/storage/database";
import { newId } from "../../src/storage/ids";
import { openFile } from "../../src/storage/open";
import { nodeSqlite } from "../storage/node";

// What an attempt changes of its benchmark is the page of a session's comparison (compared with the C#), asked of a part
// that is not saved yet: here, that each version as it opens changes nothing, and that what is typed is told.

it("says nothing of any version as it opens, and tells what is changed", async () => {
  const data = new Database(await openFile(nodeSqlite()));
  await data.addSeed(catalogues.movements, catalogues.aliases, "2026-01-05T08:00:00.000Z");
  const movements = await data.movements();
  await data.close();
  const choices = newMovementChoices(movements.values(), catalogues.movements);
  const rules = { movements, catalogue: catalogues.movements, benchmarks: catalogues.benchmarks };
  const open = (key: string, level: "rx" | "scaled" | "beginner", sex: Sex) => {
    const benchmark = catalogues.benchmarks.byKey.get(key);
    if (!benchmark) throw new Error(`No benchmark ${key}`);
    return benchmarkStepsOf(
      benchmark,
      level,
      sex,
      choices,
      {
        movement: (id) => movementChoicesFind(choices, id),
        figure: (name) => name,
        max: () => ({ max: "", estimated: false }),
        attempt: () => benchmark.name,
      },
      catalogues.benchmarks,
      "2026-12-24T17:30:00.000Z",
      "2026-12-24T18:30:00",
      newId,
    );
  };

  const said: string[] = [];
  for (const benchmark of catalogues.benchmarks.byKey.values()) {
    for (const { level } of benchmark.versions) {
      for (const sex of ["men", "women"] as const) {
        const [part] = open(benchmark.key, level, sex) ?? [];
        const changes = part && stepsBenchmarkChanges(part, { ...rules, athlete: { ...newAthlete(), sex } });
        if (changes?.length !== 0) said.push(`${benchmark.key} ${level} ${sex}: ${JSON.stringify(changes)}`);
      }
    }
  }
  expect(said).toEqual([]);

  const man = { ...rules, athlete: { ...newAthlete(), sex: "men" as Sex } };
  const [fran] = open("fran", "rx", "men") ?? [];
  if (!fran) throw new Error("No Fran");
  const [block] = fran.blocks;
  const [thruster, pullUp] = block?.lines ?? [];
  if (!block || !thruster || !pullUp) throw new Error("No lines");
  const changes = (lines: typeof block.lines, more = {}) =>
    stepsBenchmarkChanges({ ...fran, ...more, blocks: [{ ...block, lines }] }, man).map(({ change, movement }) =>
      `${change} ${movement ?? ""}`.trim(),
    );
  expect(changes([thruster], { cap: "10" })).toEqual(["timeCap", "lineRemoved Pull-up"]);
  expect(changes([thruster, { ...pullUp, id: "new:Sandbag carry" } as typeof pullUp])).toEqual(["movement Pull-up"]);
  expect(changes([thruster, pullUp, { ...pullUp, id: "new:Sandbag carry" } as typeof pullUp])).toEqual([
    "lineAdded Sandbag carry",
  ]);
  // Not an attempt, or a part that cannot be saved: nothing is said.
  expect(stepsBenchmarkChanges({ ...fran, attempt: null }, man)).toEqual([]);
  expect(changes([])).toEqual([]);
});
