import type { Athlete } from "../../src/rules/athlete";
import { newAthlete } from "../../src/rules/athlete";
import type { NewSessionData } from "../../src/rules/new-session";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session } from "../../src/rules/session";
import { sessionCorrect } from "../../src/rules/session-correct";
import type { PartForm } from "../../src/rules/session-form";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movementCatalogue, movements, newId } from "../comparison/made-up";

interface Input {
  session: Session;
  performed: string;
  notes: string | null;
  rpe: number | null;
  durationMinutes: string | null;
  parts: PartForm[];
  records: RepMaxRecord[];
  defaults: Pick<Athlete, "defaultBoxCm" | "defaultDumbbellKg" | "defaultKettlebellKg">;
  now: string;
  localNow: string;
}

const data: NewSessionData = {
  movements,
  catalogue: movementCatalogue,
  benchmarks: benchmarkCatalogue,
  athlete: newAthlete(),
  athleteId: "athlete",
  records: [],
};

compare("session-corrections", ({ session, records, defaults, now, localNow, notes, ...typed }: Input) =>
  sessionCorrect(
    session,
    { ...typed, notes: notes ?? "" },
    { ...data, records, athlete: { ...data.athlete, ...defaults } },
    now,
    localNow,
    newId,
  ),
);
