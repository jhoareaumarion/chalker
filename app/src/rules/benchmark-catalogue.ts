import type { Decimal } from "./decimal";
import { amrapPartHasBuyIn, emomPartInTurn, type PartType, type SessionPart, type UnitValue } from "./session";
import type { Sex } from "./sex";

// BenchmarkCatalogue.cs: the data. Reading and checking the seed comes with #1074.

/** The three versions of a benchmark, which are also their stored codes. */
export type BenchmarkLevel = "rx" | "scaled" | "beginner";

export interface BenchmarkLoad {
  readonly menKg: Decimal;
  readonly womenKg: Decimal;
}

/** A movement line of a version: one entry of `reps` per set, null for a set without reps. */
export interface BenchmarkLine {
  /** The name of a movement of the catalogue. */
  readonly movement: string;
  readonly reps: readonly (number | null)[];
  readonly load: BenchmarkLoad | null;
  /** The quantities that are not a load. */
  readonly quantities: readonly UnitValue[];
}

/** One version of a benchmark. Only the parameters of its type are set. */
export interface BenchmarkVersion {
  readonly level: BenchmarkLevel;
  /** What the fields cannot hold, in French. */
  readonly description: string | null;
  readonly durationSeconds: number | null;
  readonly timeCapSeconds: number | null;
  readonly intervalSeconds: number | null;
  readonly intervalCount: number | null;
  readonly lines: readonly BenchmarkLine[];
}

/** A WOD of the seed in three versions. */
export interface Benchmark {
  readonly key: string;
  readonly name: string;
  readonly type: PartType;
  readonly versions: readonly BenchmarkVersion[];
}

/** The benchmarks: `newBenchmarkCatalogue` makes one. */
export interface BenchmarkCatalogue {
  readonly all: readonly Benchmark[];
  readonly byKey: ReadonlyMap<string, Benchmark>;
}

export const newBenchmarkCatalogue = (benchmarks: readonly Benchmark[]): BenchmarkCatalogue => ({
  all: benchmarks,
  byKey: new Map(benchmarks.map((b) => [b.key, b])),
});

/** The benchmark with this key, if any: a key the seed no longer has counts as none. */
export const benchmarkCatalogueFind = (catalogue: BenchmarkCatalogue, key: string | null): Benchmark | null =>
  (key === null ? undefined : catalogue.byKey.get(key)) ?? null;

/** The load of the column that applies. */
export const benchmarkLoadFor = (load: BenchmarkLoad, sex: Sex) => (sex === "men" ? load.menKg : load.womenKg);

/** The version of this level: every benchmark has the three. */
export function benchmarkVersion(benchmark: Benchmark, level: BenchmarkLevel): BenchmarkVersion {
  const version = benchmark.versions.find((v) => v.level === level);
  if (!version) throw new RangeError(`"${benchmark.key}" has no version ${level}`);
  return version;
}

/** Whether a part can be an attempt of it: with a buy-in, movements in turn or blocks, it is another WOD. */
export function benchmarkFits(benchmark: Benchmark, part: SessionPart): boolean {
  if (part.type !== benchmark.type) return false;
  switch (part.type) {
    case "amrap":
      return !amrapPartHasBuyIn(part);
    case "for_time":
      return part.blockRounds === null;
    case "emom":
      return !emomPartInTurn(part);
    default:
      return false;
  }
}
