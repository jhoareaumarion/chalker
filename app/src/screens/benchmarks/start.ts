import { catalogues } from "../../catalogues";
import { localNow } from "../../clock";
import { allMovements } from "../../data/shared";
import { type Benchmark, type BenchmarkLevel, benchmarkVersion } from "../../rules/benchmark-catalogue";
import { benchmarkStepsOf } from "../../rules/benchmark-pages";
import { movementChoicesFind, newMovementChoices } from "../../rules/movement-choices";
import { partTextBenchmarkName } from "../../rules/part-text";
import type { Sex } from "../../rules/sex";
import { newId } from "../../storage/ids";
import { database } from "../../storage/storage";
import { openFilledEntry } from "../entry/openEntry";
import { partWords } from "../sessions/words";
import { benchmarkTexts } from "./words";

/** Opens the entry of a new session on the version chosen, at its date and its score: « /sessions/new/filled ». */
export async function startBenchmark(benchmark: Benchmark, level: BenchmarkLevel, loads: Sex) {
  const data = await database();
  const choices = newMovementChoices((await allMovements(data)).values(), catalogues.movements);
  const name = partTextBenchmarkName(partWords, benchmark, benchmarkVersion(benchmark, level));
  const { day, time } = localNow();
  const parts = benchmarkStepsOf(
    benchmark,
    level,
    loads,
    choices,
    {
      movement: (id) => movementChoicesFind(choices, id),
      figure: (movement) => movement,
      // No benchmark is a Force part, the only one that asks for a max.
      max: () => ({ max: "", estimated: false }),
      attempt: () => name,
    },
    catalogues.benchmarks,
    new Date().toISOString(),
    `${day}T${time.slice(0, 5)}:00`,
    newId,
  );
  if (!parts) throw new Error(`The benchmark ${benchmark.key} cannot be started`);
  openFilledEntry(parts, benchmarkTexts("Filled.Benchmark", name));
}
