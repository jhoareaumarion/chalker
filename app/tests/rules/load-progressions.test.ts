import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { loadProgressionNext } from "../../src/rules/load-progression";
import { PRESCRIPTION_BASE, PRESCRIPTION_STRENGTH, type Prescription } from "../../src/rules/renfo-planner";
import type { Session } from "../../src/rules/session";
import type { StandardKind } from "../../src/rules/standards";
import { compare } from "../comparison/compare";
import { accessory, line, movement, movements, newId, quantity, session } from "../comparison/made-up";

interface Input {
  sessions: Session[];
  movementId: string;
  bell: StandardKind | null;
  barbell: boolean;
  proposed: Prescription;
}

compare("load-progressions", ({ sessions, movementId, bell, barbell, proposed }: Input) =>
  loadProgressionNext(sessions, movements, movementId, bell, barbell, proposed, true),
);

describe("the load after a session adjusted before its run, in the app (#1366)", () => {
  const row = movement("Barbell row").id;

  const done = (day: string, kg: number, adjustment?: Session["adjustment"]) =>
    session(day, [accessory([line("Barbell row", [12], [quantity("kg", kg)])], { times: 4 })], {
      plannedSets: Array.from({ length: 4 }, (_, position) => ({
        id: newId(),
        position,
        movementId: row,
        reps: 12,
        loadKg: Decimal.of(kg),
        pair: false,
        seconds: null,
        heldSeconds: null,
        isWarmup: false,
      })),
      ...(adjustment && { adjustment }),
    });

  const next = (...sessions: Session[]) =>
    loadProgressionNext(sessions, movements, row, null, true, PRESCRIPTION_BASE)?.loadKg.toString();

  it("passes over the loads that were lightened", () => {
    expect(next(done("2026-01-12", 45, "lighten"), done("2026-01-10", 60))).toBe("60");
    expect(next(done("2026-01-12", 45, "lighten"))).toBeUndefined();
  });

  it("reads a session of which only the WOD was lightened", () => {
    expect(next(done("2026-01-12", 65, "lightenWod"), done("2026-01-10", 60))).toBe("65");
  });
});

// The site starts from the heaviest load whatever was missed with it (#1350): its cases have one load a session.
describe("the load after a plan done with several loads, in the app", () => {
  type Done = readonly (readonly [kg: string, reps: number])[];

  const curl = movement("Bicep curl").id;

  const next = (done: Done, reps = 12, proposed: Prescription = PRESCRIPTION_BASE, planned = done.length) => {
    const plan = session(
      "2026-01-10",
      done.map(([kg, count]) => accessory([line("Bicep curl", [count], [quantity("kg", kg)])])),
      {
        plannedSets: Array.from({ length: planned }, (_, position) => ({
          id: newId(),
          position,
          movementId: curl,
          reps,
          loadKg: Decimal.of(10),
          pair: false,
          seconds: null,
          heldSeconds: null,
          isWarmup: false,
        })),
      },
    );
    return loadProgressionNext([plan], movements, curl, "dumbbell", false, proposed)?.loadKg.toString();
  };

  it("leaves out a heavier load that was missed, even when another set of it went well", () => {
    expect(
      next([
        ["10", 12],
        ["10", 12],
        ["17.5", 8],
        ["17.5", 12],
      ]),
    ).toBe("10");
  });

  it("keeps the heaviest of the loads that went well, without a step", () => {
    expect(
      next([
        ["10", 15],
        ["12.5", 15],
        ["15", 15],
        ["20", 11],
      ]),
    ).toBe("15");
  });

  it("keeps a heavier load that went well after a lighter one was missed", () => {
    expect(
      next([
        ["12.5", 10],
        ["12.5", 12],
        ["15", 12],
      ]),
    ).toBe("15");
  });

  it("steps down from the lightest when every load was missed", () => {
    expect(
      next([
        ["15", 11],
        ["17.5", 9],
      ]),
    ).toBe("12.5");
  });

  it("steps up from the heaviest when every planned set reached the top", () => {
    expect(
      next([
        ["12.5", 20],
        ["15", 20],
      ]),
    ).toBe("17.5");
    expect(
      next(
        [
          ["12.5", 20],
          ["15", 20],
        ],
        12,
        PRESCRIPTION_BASE,
        3,
      ),
    ).toBe("15");
  });

  it("does not step up at 15 reps when the next load is far (ADR 0075)", () => {
    expect(
      next([
        ["15", 15],
        ["15", 15],
      ]),
    ).toBe("15");
  });

  it("judges a plan in strength against its own target", () => {
    expect(
      next(
        [
          ["15", 5],
          ["17.5", 3],
          ["20", 2],
        ],
        5,
        PRESCRIPTION_STRENGTH,
      ),
    ).toBe("17.5");
  });
});
