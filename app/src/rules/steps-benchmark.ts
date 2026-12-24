import type { PrescriptionDifference } from "./benchmark-prescription";
import { sessionModifications } from "./benchmark-prescription-rules";
import { type NewSessionData, newSessionFields } from "./new-session";
import type { SessionPart } from "./session";
import { sessionInputValidate } from "./session-input";
import { sessionCreate } from "./session-rules";
import type { StepsPart } from "./session-steps";
import { stepsPartForm } from "./steps-rules";

// steps-edit.js, `changesOf`: what an attempt changes of its benchmark, said while it is entered. The site compares the
// part with what it was filled with; here the part is read as it would be saved, and compared with its version as on the
// page of its session.

export type StepsBenchmarkData = Pick<NewSessionData, "movements" | "catalogue" | "benchmarks" | "athlete">;

/** Any date: the part is checked as a plan of that very moment, which asks for no score. */
const WHEN = "2000-01-01T00:00:00";

/** What a saved part changes of the benchmark it is an attempt of; empty for any other part. */
export function stepsBenchmarkSavedChanges(
  part: SessionPart,
  data: StepsBenchmarkData,
): readonly PrescriptionDifference[] {
  const session = sessionCreate(
    { performedOn: "2000-01-01", performedAt: WHEN, notes: null, rpe: null, parts: [], planned: false },
    WHEN,
    () => "",
  );
  const found = sessionModifications(data.benchmarks, { ...session, parts: [part] }, data.movements, data.athlete.sex);
  return found[part.id] ?? [];
}

/** The same for a part of the pages; empty while it cannot be saved. */
export function stepsBenchmarkChanges(part: StepsPart, data: StepsBenchmarkData): readonly PrescriptionDifference[] {
  if (part.attempt === null) return [];
  let ids = 0;
  const newId = () => `attempt-${ids++}`;
  const whole = { ...data, athleteId: "", records: [] };
  const { fields, movements } = newSessionFields([stepsPartForm(part, true)], whole, WHEN, newId);
  const { value } = sessionInputValidate(WHEN, null, fields, WHEN, true, true, data.benchmarks, newId);
  const [saved] = value ? sessionCreate(value, WHEN, newId).parts : [];
  if (!saved) return [];
  const known = new Map(movements.map((movement) => [movement.id, movement]));
  return stepsBenchmarkSavedChanges(saved, { ...data, movements: known });
}
