import { type BenchmarkCatalogue, benchmarkCatalogueFind } from "./benchmark-catalogue";
import { PART_MOVEMENT_MAX_SETS, SESSION_PART_MAX_TIMES } from "./session";
import {
  isBlank,
  type LevelFromCode,
  type LineFields,
  newLineSetFields,
  newPartFields,
  type PartFields,
  sessionInputRestDuration,
  typed,
  wholeNumber,
} from "./session-fields";

// OlderFormats.cs: the older formats of a part that have an equivalent today, brought to it at each save (ADR 0054).

/** The parts as typed, in the formats of today; each keeps its place, so that an error still names its part. */
export function olderFormatsConverted(
  parts: readonly PartFields[],
  benchmarks: BenchmarkCatalogue | null,
  levelFromCode: LevelFromCode,
): readonly PartFields[] {
  // A session is not made of rests: one that would be is left as it is.
  const trains = parts.some((p) => p.type !== "rest" && onlyRest(p) === null);
  return parts.map((part) => {
    if (part.type === "for_time") return inRounds(part, benchmarks, levelFromCode);
    if (part.type !== "accessory") return part;
    const rest = trains ? onlyRest(part) : null;
    return rest ? newPartFields("rest", { sourceText: part.sourceText, rest: rest.reps }) : restsPerSet(part);
  });
}

/** A For Time done N times is one block of N rounds; an attempt of a benchmark keeps its count. */
function inRounds(part: PartFields, benchmarks: BenchmarkCatalogue | null, levelFromCode: LevelFromCode): PartFields {
  const times = count(part);
  const attempt =
    benchmarks !== null &&
    benchmarkCatalogueFind(benchmarks, part.benchmarkKey)?.type === "for_time" &&
    levelFromCode(part.benchmarkVersion) !== null;
  if (part.blockRounds?.length || times === null || times <= 1 || attempt) return part;
  const movements = (part.movements ?? []).map((line) => ({ ...line, block: 0 }));
  return { ...part, times: null, blockRounds: [String(times)], movements };
}

/** In a Renfo done once, a rest said once is taken after each set: as many times as the movement with the most sets. */
function restsPerSet(part: PartFields): PartFields {
  const lines = part.movements ?? [];
  const most = isDoneOnce(part) ? Math.max(0, ...lines.filter((l) => !l.isRest).map(sets)) : 0;
  if (most <= 1 || most > PART_MOVEMENT_MAX_SETS || !lines.some(isSaidOnce)) return part;
  return {
    ...part,
    movements: lines.map((line) =>
      isSaidOnce(line)
        ? { ...line, moreSets: Array.from({ length: most - 1 }, () => newLineSetFields(line.reps)) }
        : line,
    ),
  };
}

/** The rest of a Renfo that holds nothing else, nor a word that a rest between two parts would lose; null for any other. */
function onlyRest(part: PartFields): LineFields | null {
  const [only, ...others] = part.movements ?? [];
  const alone = part.type === "accessory" && !part.warmup && only !== undefined && others.length === 0;
  return alone && isBlank(part.description) && isDoneOnce(part) && isSaidOnce(only) ? only : null;
}

const isSaidOnce = (line: LineFields) =>
  line.isRest && sets(line) === 1 && (sessionInputRestDuration(line.reps) ?? 0) > 0;

const sets = (line: LineFields) => 1 + (line.moreSets?.length ?? 0);

function isDoneOnce(part: PartFields): boolean {
  const [only, ...others] = part.blockRounds ?? [];
  if (only === undefined) return count(part) === 1;
  return others.length === 0 && typed(only) === "1";
}

/** The times a part is done, 1 when blank; null when they are refused. */
function count(part: PartFields): number | null {
  const text = typed(part.times);
  const times = text === "" ? 1 : wholeNumber(text);
  return times !== null && times >= 1 && times <= SESSION_PART_MAX_TIMES ? times : null;
}
