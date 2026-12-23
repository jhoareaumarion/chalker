import {
  type BenchmarkCatalogue,
  type BenchmarkLine,
  type BenchmarkVersion,
  benchmarkCatalogueFind,
  benchmarkFits,
  benchmarkLoadFor,
  benchmarkVersion,
} from "./benchmark-catalogue";
import type { PrescriptionChange, PrescriptionDifference } from "./benchmark-prescription";
import { Decimal } from "./decimal";
import type { Movements } from "./movement";
import type { QuantityUnit } from "./quantity";
import { type PartLine, type Session, type SessionPart, sessionPartLines, type UnitValue } from "./session";
import type { Sex } from "./sex";

// BenchmarkPrescription.cs: what an attempt changes against the prescription of its benchmark version (ADR 0047),
// derived on each view, never stored.

const difference = (
  change: PrescriptionChange,
  line = -1,
  movement: string | null = null,
  prescribed: Decimal | number | null = null,
  unit: QuantityUnit | null = null,
): PrescriptionDifference => ({
  change,
  line,
  movement,
  prescribed: typeof prescribed === "number" ? Decimal.of(prescribed) : prescribed,
  unit,
});

/**
 * What `part` changes against `version`, empty when it is done as prescribed: the type's parameters, the times, and line
 * by line the movement (by name), the number of sets, each set's reps and the quantities the version prescribes. The
 * description is not compared, nor a quantity the version leaves out. Lines are compared by position. While `loads` is
 * null, loads are not compared.
 */
export function benchmarkPrescriptionDifferences(
  part: SessionPart,
  movements: Movements,
  version: BenchmarkVersion,
  loads: Sex | null,
): readonly PrescriptionDifference[] {
  const found: PrescriptionDifference[] = [];
  switch (part.type) {
    case "amrap":
      if (version.durationSeconds !== null && part.durationSeconds !== version.durationSeconds) {
        found.push(difference("duration", -1, null, version.durationSeconds));
      }
      break;
    case "for_time":
      if (part.timeCapSeconds !== version.timeCapSeconds) {
        found.push(difference("timeCap", -1, null, version.timeCapSeconds));
      }
      break;
    case "emom":
      if (version.intervalSeconds !== null && part.intervalSeconds !== version.intervalSeconds) {
        found.push(difference("intervalSeconds", -1, null, version.intervalSeconds));
      }
      if (version.intervalCount !== null && part.intervalCount !== version.intervalCount) {
        found.push(difference("intervalCount", -1, null, version.intervalCount));
      }
      break;
  }

  if (part.times !== 1) found.push(difference("times", -1, null, 1));

  const lines = sessionPartLines(part);
  for (let i = 0; i < Math.max(lines.length, version.lines.length); i++) {
    const done = lines[i];
    const prescribed = version.lines[i];
    if (done && prescribed) compareLine(i, done, movements, prescribed, loads, found);
    else if (done) found.push(difference("lineAdded", i, movements.get(done[0].movementId)?.name ?? null));
    else if (prescribed) found.push(difference("lineRemoved", i, prescribed.movement));
  }

  return found;
}

function compareLine(
  index: number,
  sets: PartLine,
  movements: Movements,
  line: BenchmarkLine,
  loads: Sex | null,
  found: PrescriptionDifference[],
): void {
  if ((movements.get(sets[0].movementId)?.name ?? null) !== line.movement) {
    found.push(difference("movement", index, line.movement));
  }

  if (sets.length !== line.reps.length) {
    found.push(difference("sets", index, line.movement, line.reps.length));
  } else if (sets.some((set, n) => set.reps !== line.reps[n])) {
    found.push(difference("reps", index, line.movement));
  }

  // The quantities the version prescribes: its load for the athlete's column, else its own. A set that lacks one or has
  // another value changes the line, once per unit.
  const prescribed: readonly UnitValue[] = line.load
    ? loads
      ? [{ unit: "kg", value: benchmarkLoadFor(line.load, loads) }]
      : []
    : line.quantities;
  for (const { unit, value } of prescribed) {
    if (sets.some((set) => !set.quantities.find((q) => q.unit === unit)?.value.equals(value))) {
      found.push(difference("quantity", index, line.movement, value, unit));
    }
  }
}

// Pages/Sessions/Index.cshtml.cs, `Modifications`.

/**
 * The differences of each part of a done session that is an attempt of a benchmark of the catalogue, by the id of the
 * part, empty for one done as prescribed. Nothing for a plan.
 */
export function sessionModifications(
  catalogue: BenchmarkCatalogue,
  session: Session,
  movements: Movements,
  loads: Sex | null,
): Readonly<Record<string, readonly PrescriptionDifference[]>> {
  if (session.isPlanned) return {};
  const found: [string, readonly PrescriptionDifference[]][] = [];
  for (const part of session.parts) {
    const benchmark = benchmarkCatalogueFind(catalogue, part.benchmarkKey);
    if (benchmark === null || part.benchmarkVersion === null || !benchmarkFits(benchmark, part)) continue;
    const version = benchmarkVersion(benchmark, part.benchmarkVersion);
    found.push([part.id, benchmarkPrescriptionDifferences(part, movements, version, loads)]);
  }
  return Object.fromEntries(found);
}
