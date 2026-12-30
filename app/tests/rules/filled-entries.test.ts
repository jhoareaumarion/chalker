import { describe, expect, it } from "vitest";
import { sessionAgainDate, sessionAgainPartsOf } from "../../src/rules/filled-entry";
import { newMovementChoices } from "../../src/rules/movement-choices";
import type { Session, SessionPart } from "../../src/rules/session";
import type { StepsMovement } from "../../src/rules/steps-form-model";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movementCatalogue, movements, newId } from "../comparison/made-up";

interface Input {
  session: Session;
  choices: (StepsMovement & { figure: string })[];
}

const choices = newMovementChoices(movements.values(), movementCatalogue);

compare("filled-entries", ({ session, choices: used }: Input) => {
  const source = {
    movement: (id: string) => used.find((m) => m.id === id) ?? null,
    figure: (name: string) => used.find((m) => m.name === name)?.figure ?? "neutral",
    max: () => ({ max: "", estimated: false }),
    attempt: (part: SessionPart) => part.benchmarkKey,
    asSite: true as const,
  };
  const parts = sessionAgainPartsOf(
    session,
    movements,
    { choices, source, benchmarks: benchmarkCatalogue },
    "2026-12-31T17:30:00.000Z",
    "2026-12-31T18:30:00",
    newId,
  );
  // What the form of the site posts for a part that is not touched: the app keeps the part itself.
  return parts?.map((part) => ({ ...part, fields: [] })) ?? null;
});

// SessionFormModel.DateToDoAgain, which needs the database of the site (CopySessionTests.cs).
describe("the date of a session done again", () => {
  const session = (...types: SessionPart["type"][]) =>
    ({ performedAt: "10:30:00", parts: types.map((type) => ({ type })) }) as unknown as Session;

  it("is now with a WOD, whatever else it has", () => {
    for (const type of ["amrap", "for_time", "emom"] as const) {
      expect(sessionAgainDate(session("strength", type), "2026-12-31T18:30:59")).toBe("2026-12-31T18:30");
    }
  });

  it("is the next day at the same time without one", () => {
    const parts = ["strength", "accessory", "rest", "free_form"] as const;
    expect(sessionAgainDate(session(...parts), "2026-12-31T18:30:00")).toBe("2027-01-01T10:30");
  });
});
