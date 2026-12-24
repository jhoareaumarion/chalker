import type { BenchmarkLevel, BenchmarkVersion } from "../../src/rules/benchmark-catalogue";
import { benchmarkVersion } from "../../src/rules/benchmark-catalogue";
import { benchmarkStepsOf, benchmarkTextLines, benchmarkTextSummary } from "../../src/rules/benchmark-pages";
import { newMovementChoices } from "../../src/rules/movement-choices";
import { type StepsMovement, stepsFormModelCountOf, stepsFormModelLoadOf } from "../../src/rules/steps-form-model";
import type { Sex } from "../../src/rules/sex";
import sessions from "../../src/texts/benchmarks.fr.json";
import { reader } from "../../src/texts/texts";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movementCatalogue, movements, newId } from "../comparison/made-up";

const words = reader(sessions);

type Input =
  | { version: BenchmarkVersion }
  | { benchmark: string; level: BenchmarkLevel; loads: Sex | null; choices?: (StepsMovement & { figure: string })[] };

const choices = newMovementChoices(movements.values(), movementCatalogue);

compare("benchmark-pages", (input: Input) => {
  if ("version" in input) return { lines: benchmarkTextLines(input.version, "men") };
  const benchmark = benchmarkCatalogue.byKey.get(input.benchmark);
  if (!benchmark) throw new Error(`No benchmark ${input.benchmark}`);
  const version = benchmarkVersion(benchmark, input.level);
  const used = input.choices;
  if (!used) {
    return {
      lines: benchmarkTextLines(version, input.loads),
      summary: benchmarkTextSummary(benchmark, version, input.loads, words),
    };
  }
  return benchmarkStepsOf(
    benchmark,
    input.level,
    input.loads as Sex,
    choices,
    {
      movement: (id) => used.find((m) => m.id === id) ?? null,
      figure: (name) => used.find((m) => m.name === name)?.figure ?? "neutral",
      max: () => ({ max: "", estimated: false }),
      attempt: () => `${benchmark.name} · ${input.level === "rx" ? "Rx" : input.level === "scaled" ? "Scaled" : "Beginner"}`,
    },
    benchmarkCatalogue,
    "2026-12-10T18:30:00.000Z",
    "2026-12-10T18:30:00",
    newId,
  )?.map((part) => ({ ...part, fields: [] }));
});
