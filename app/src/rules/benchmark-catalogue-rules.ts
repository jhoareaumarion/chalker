import {
  type Benchmark,
  type BenchmarkCatalogue,
  type BenchmarkLevel,
  type BenchmarkLine,
  type BenchmarkVersion,
  newBenchmarkCatalogue,
} from "./benchmark-catalogue";
import type { Decimal } from "./decimal";
import { KILOGRAMS_MAX } from "./kilograms";
import { movementKeyOf } from "./movement";
import { type MovementCatalogue, movementCatalogueFind, seedMovementDefaultUnit } from "./movement-catalogue";
import { quantityFromCode, quantityMax } from "./quantity";
import { decimal, InvalidCatalogueError, list, optional, readSeedFile, record, text, whole } from "./seed-file";
import {
  PART_MOVEMENT_MAX_PER_PART,
  PART_MOVEMENT_MAX_REPS,
  PART_MOVEMENT_MAX_SETS,
  type PartType,
  SESSION_PART_DESCRIPTION_MAX_LENGTH,
  type UnitValue,
} from "./session";
import { trim } from "./strings";

// BenchmarkCatalogue.cs, the rest: the check of the seed and the codes of the levels.

/** The stored codes of the levels, in the order of `BenchmarkLevel`. */
export const BENCHMARK_CATALOGUE_LEVELS: readonly { readonly level: BenchmarkLevel; readonly code: string }[] = [
  { level: "rx", code: "rx" },
  { level: "scaled", code: "scaled" },
  { level: "beginner", code: "beginner" },
];

export const benchmarkCatalogueCode = (level: BenchmarkLevel): string => level;

export const benchmarkCatalogueLevelFromCode = (code: string | null): BenchmarkLevel | null =>
  BENCHMARK_CATALOGUE_LEVELS.find((l) => l.code === code)?.level ?? null;

interface SeedLine {
  movement: string | null;
  reps: number[] | null;
  sets: number | null;
  load: { men: Decimal | null; women: Decimal | null } | null;
  quantities: { unit: string | null; value: Decimal | null }[] | null;
}

interface SeedVersion {
  description: string | null;
  durationSeconds: number | null;
  timeCapSeconds: number | null;
  intervalSeconds: number | null;
  intervalCount: number | null;
  lines: SeedLine[] | null;
}

interface SeedBenchmark {
  key: string | null;
  name: string | null;
  type: string | null;
  versions: { rx: SeedVersion | null; scaled: SeedVersion | null; beginner: SeedVersion | null } | null;
}

const version = optional(
  record<SeedVersion>({
    description: optional(text),
    durationSeconds: optional(whole),
    timeCapSeconds: optional(whole),
    intervalSeconds: optional(whole),
    intervalCount: optional(whole),
    lines: optional(
      list(
        record<SeedLine>({
          movement: optional(text),
          reps: optional(list(whole)),
          sets: optional(whole),
          load: optional(record({ men: optional(decimal), women: optional(decimal) })),
          quantities: optional(list(record({ unit: optional(text), value: optional(decimal) }))),
        }),
      ),
    ),
  }),
);

const fileReader = record<{ benchmarks: SeedBenchmark[] | null }>({
  benchmarks: optional(
    list(
      record<SeedBenchmark>({
        key: optional(text),
        name: optional(text),
        type: optional(text),
        versions: optional(record({ rx: version, scaled: version, beginner: version })),
      }),
    ),
  ),
});

// `$` of C# also takes a line break at the end.
const SLUG = /^[a-z0-9]+(-[a-z0-9]+)*\n?$/;

const TYPES: Readonly<Record<string, PartType>> = { amrap: "amrap", for_time: "for_time", emom: "emom" };

// `StringComparer.OrdinalIgnoreCase`: letter by letter in upper case.
const ignoringCase = (name: string) =>
  Array.from(name, (letter) => {
    const upper = letter.toUpperCase();
    return upper.length > letter.length ? letter : upper;
  }).join("");

/** Reads and validates the seed file against the movements. Throws `InvalidCatalogueError` listing every problem. */
export function benchmarkCatalogueParse(json: string, movements: MovementCatalogue): BenchmarkCatalogue {
  const file = readSeedFile("benchmark", json, fileReader);
  const errors: string[] = [];
  const benchmarks: Benchmark[] = [];
  const keys = new Set<string>();
  const names = new Set<string>();
  for (const entry of file?.benchmarks ?? []) {
    const label = `'${entry.key ?? ""}'`;
    if (entry.key === null || !SLUG.test(entry.key)) errors.push(`${label}: a key is a lower-case slug.`);
    else if (keys.has(entry.key)) errors.push(`${label}: the key is listed twice.`);
    else keys.add(entry.key);

    if (entry.name === null || trim(entry.name) === "" || entry.name !== trim(entry.name)) {
      errors.push(`${label}: 'name' is required, without leading or trailing spaces.`);
    } else if (names.has(ignoringCase(entry.name))) {
      errors.push(`${label}: the name '${entry.name}' is listed twice.`);
    } else {
      names.add(ignoringCase(entry.name));
    }

    const type = entry.type !== null && Object.hasOwn(TYPES, entry.type) ? TYPES[entry.type] : undefined;
    if (type === undefined) {
      errors.push(`${label}: 'type' is one of ${Object.keys(TYPES).join(", ")}.`);
      continue;
    }

    const versions: BenchmarkVersion[] = [];
    for (const { level } of BENCHMARK_CATALOGUE_LEVELS) {
      const where = `${label} ${level}`;
      const seed = entry.versions?.[level] ?? null;
      if (seed === null) {
        errors.push(`${where}: the version is missing; a benchmark has rx, scaled and beginner.`);
        continue;
      }
      versions.push(parseVersion(level, seed, type, where, movements, errors));
    }
    benchmarks.push({ key: entry.key ?? "", name: entry.name ?? "", type, versions });
  }

  if (benchmarks.length === 0) errors.push("The file lists no benchmark.");
  if (errors.length > 0) throw new InvalidCatalogueError("benchmark", errors);
  return newBenchmarkCatalogue(benchmarks);
}

function parseVersion(
  level: BenchmarkLevel,
  seed: SeedVersion,
  type: PartType,
  where: string,
  movements: MovementCatalogue,
  errors: string[],
): BenchmarkVersion {
  // The bounds of the form and of the table's check constraints.
  function check(field: string, value: number | null, used: boolean, min: number, max: number) {
    if (used && (value === null || value < min || value > max)) {
      errors.push(`${where}: '${field}' is required for this type, ${min} to ${max}.`);
    } else if (!used && value !== null) {
      errors.push(`${where}: '${field}' does not apply to this type.`);
    }
  }

  check("durationSeconds", seed.durationSeconds, type === "amrap", 1, 7200);
  check("timeCapSeconds", seed.timeCapSeconds, type === "for_time", 1, 7200);
  check("intervalSeconds", seed.intervalSeconds, type === "emom", 10, 600);
  check("intervalCount", seed.intervalCount, type === "emom", 1, 120);

  const { description } = seed;
  if (description !== null && (trim(description) === "" || description.length > SESSION_PART_DESCRIPTION_MAX_LENGTH)) {
    errors.push(`${where}: a 'description' has 1 to ${SESSION_PART_DESCRIPTION_MAX_LENGTH} characters.`);
  }

  const lines = seed.lines ?? [];
  if (lines.length === 0 || lines.length > PART_MOVEMENT_MAX_PER_PART) {
    errors.push(`${where}: a version has 1 to ${PART_MOVEMENT_MAX_PER_PART} lines.`);
  }

  return {
    level,
    description,
    durationSeconds: seed.durationSeconds,
    timeCapSeconds: seed.timeCapSeconds,
    intervalSeconds: seed.intervalSeconds,
    intervalCount: seed.intervalCount,
    lines: lines.map((line) => parseLine(line, where, movements, errors)),
  };
}

function parseLine(line: SeedLine, where: string, movements: MovementCatalogue, errors: string[]): BenchmarkLine {
  const label = `${where} '${line.movement ?? ""}'`;
  const movement = line.movement === null ? null : movementCatalogueFind(movements, movementKeyOf(line.movement));
  if (movement === null || movement.name !== line.movement || movement.isRest) {
    errors.push(`${label}: the movement is not in movements.json, or not written as there, or is the rest.`);
  }

  let reps: (number | null)[];
  let count: number;
  if (line.reps !== null) {
    reps = line.reps;
    count = reps.length;
    if (line.sets !== null) {
      errors.push(`${label}: 'sets' is only for a line without reps; 'reps' gives one set per entry.`);
    }
    if (line.reps.some((r) => r < 1 || r > PART_MOVEMENT_MAX_REPS)) {
      errors.push(`${label}: reps are 1 to ${PART_MOVEMENT_MAX_REPS}.`);
    }
  } else {
    // The C# fails on a count below 0; here it is one more count that is refused.
    count = Math.max(0, line.sets ?? 0);
    reps = Array.from({ length: Math.min(count, PART_MOVEMENT_MAX_SETS) }, () => null);
  }
  if (count === 0 || count > PART_MOVEMENT_MAX_SETS) {
    errors.push(`${label}: a line has 1 to ${PART_MOVEMENT_MAX_SETS} sets.`);
  }

  let load: BenchmarkLine["load"] = null;
  if (line.load !== null) {
    if (movement !== null && seedMovementDefaultUnit(movement) !== "kg") {
      errors.push(`${label}: the movement takes no load.`);
    }
    const { men, women } = line.load;
    const fits = (kg: Decimal | null): kg is Decimal => kg?.greaterThan(0) === true && !kg.greaterThan(KILOGRAMS_MAX);
    if (!fits(men) || !fits(women)) {
      errors.push(`${label}: a load has 'men' and 'women', each above 0 and at most ${KILOGRAMS_MAX} kg.`);
    } else {
      load = { menKg: men, womenKg: women };
    }
  }

  const quantities: UnitValue[] = [];
  for (const quantity of line.quantities ?? []) {
    const unit = quantityFromCode(quantity.unit);
    const { value } = quantity;
    if (unit === null || unit === "kg") {
      errors.push(`${label}: '${quantity.unit ?? ""}' is not a unit of a quantity; a load is given in 'load'.`);
    } else if (movement?.isLift) {
      errors.push(`${label}: a lift takes a load only.`);
    } else if (value === null || !value.greaterThan(0) || value.greaterThan(quantityMax(unit)) || value.scale > 2) {
      // The site writes the maximum as in French.
      const max = quantityMax(unit).toString().replace(".", ",");
      errors.push(`${label}: a ${quantity.unit} quantity is above 0, at most ${max}, with up to 2 decimals.`);
    } else if (quantities.some((q) => q.unit === unit)) {
      errors.push(`${label}: the unit ${quantity.unit} is given twice.`);
    } else {
      quantities.push({ unit, value });
    }
  }
  if (line.reps === null && quantities.length === 0) {
    errors.push(`${label}: a line without reps has a quantity, such as a distance.`);
  }

  return { movement: movement?.name ?? line.movement ?? "", reps, load, quantities };
}
