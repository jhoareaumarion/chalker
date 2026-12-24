import { describe, expect, it } from "vitest";
import { type Athlete, newAthlete } from "../../src/rules/athlete";
import { type NewSessionData, newSessionRecord, newSessionResolve } from "../../src/rules/new-session";
import { prAttemptsReaderLoad } from "../../src/rules/pr-attempts-reader";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import { newPartForm, type PartForm } from "../../src/rules/session-form";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movementCatalogue, movements, newId } from "../comparison/made-up";

interface Input {
  performed: string;
  notes: string | null;
  rpe: number | null;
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

compare("new-sessions", ({ performed, notes, rpe, parts, records, defaults, now, localNow }: Input) => {
  const result = newSessionRecord(
    { performed, notes: notes ?? "", rpe, parts },
    { ...data, records, athlete: { ...data.athlete, ...defaults } },
    now,
    localNow,
    newId,
  );
  if (!result.recorded) return { ...result, toAttempt: null };
  // What the board shows after it.
  const { session, removed, added } = result.recorded;
  const held = [...records.filter((record) => !removed.includes(record)), ...added];
  const read = { sessions: [session], records: held, movements: [...movements.values()], dismissals: [] };
  return { ...result, toAttempt: prAttemptsReaderLoad(read, movementCatalogue, localNow.slice(0, 10)) };
});

describe("Movements that the catalogue lacks", () => {
  const now = "2026-12-24T10:00:00.000Z";
  const resolve = (...names: string[]) =>
    newSessionResolve([newPartForm({ movements: names })], movements, "athlete", now, newId);

  it("are added once each, by the athlete, as no lift", () => {
    const { parts, added } = resolve("new: Sandbag  carry ", "new:sandbag  CARRY", "new:Tyre flip");
    expect(added.map(({ name, nameKey }) => [name, nameKey])).toEqual([
      ["Sandbag  carry", "sandbag  carry"],
      ["Tyre flip", "tyre flip"],
    ]);
    expect(added[0]).toMatchObject({ isLift: false, createdByAthleteId: "athlete", createdAt: now, completedAt: null });
    expect(parts[0]?.movements).toEqual([added[0]?.id, added[0]?.id, added[1]?.id]);
  });

  it("are those of the catalogue when it has the name since", () => {
    const [known] = [...movements.values()];
    const { parts, added } = resolve(`new:${known?.name.toUpperCase()}`);
    expect(added).toEqual([]);
    expect(parts[0]?.movements).toEqual([known?.id]);
  });

  it("are left out when no movement can have the name", () => {
    expect(resolve("new:a", `new:${"a".repeat(61)}`).added).toEqual([]);
  });
});
