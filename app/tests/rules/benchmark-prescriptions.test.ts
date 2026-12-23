import type { BenchmarkVersion } from "../../src/rules/benchmark-catalogue";
import { benchmarkPrescriptionDifferences } from "../../src/rules/benchmark-prescription-rules";
import type { SessionPart } from "../../src/rules/session";
import type { Sex } from "../../src/rules/sex";
import { compare } from "../comparison/compare";
import { movements } from "../comparison/made-up";

interface One {
  part: SessionPart;
  version: BenchmarkVersion;
  loads: Sex | null;
}

type Input = One | { done: readonly One[] } | { parts: readonly SessionPart[]; versions: readonly BenchmarkVersion[] };

const of = ({ part, version, loads }: One) => benchmarkPrescriptionDifferences(part, movements, version, loads);

compare("benchmark-prescriptions", (input: Input) => {
  if ("done" in input) return input.done.map(of);
  if ("parts" in input) {
    return input.parts.map((part) => input.versions.map((version) => of({ part, version, loads: "men" })));
  }
  return of(input);
});
