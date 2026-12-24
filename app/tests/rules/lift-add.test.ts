import { describe, expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { liftAdditionOf } from "../../src/rules/lift-add";
import type { Movement } from "../../src/rules/movement";

// « Il manque un lift ? »: Lifts/Index.cshtml.cs.

const movement = (name: string, isLift: boolean, createdByAthleteId: string | null = null): Movement => ({
  id: name,
  name,
  nameKey: name.toLowerCase(),
  isLift,
  createdByAthleteId,
  createdAt: "",
  completedAt: null,
  completionNotifiedAt: null,
  completionSeenAt: null,
});

const movements = [movement("Back squat", true), movement("Burpee", false), movement("Sandbag carry", false, "me")];

const add = (typed: string) =>
  liftAdditionOf(typed, movements, catalogues.movements, catalogues.aliases, "me", "2026-12-24T17:30:00Z", () => "new");

describe("a lift that the catalogue lacks", () => {
  it("is a lift of the athlete, under the name as typed, trimmed", () => {
    expect(add("  zercher squat ")).toEqual({
      added: {
        ...movement("zercher squat", true, "me"),
        id: "new",
        createdAt: "2026-12-24T17:30:00Z",
      },
    });
  });

  it("has a name of 2 to 60 characters", () => {
    for (const typed of [" a ", "a".repeat(61)]) expect(add(typed)).toEqual({ error: "length" });
  });

  it.each([
    ["back squat", "Back squat", true],
    ["Back-squats", "Back squat", true],
    ["Squat arrière", "Back squat", true],
    // As on the site, a movement that is no lift takes the name too, and does not become one.
    ["burpee", "Burpee", false],
    ["sandbag carry", "Sandbag carry", false],
  ])("« %s » is « %s », already there", (typed, name, isLift) => {
    expect(add(typed)).toMatchObject({ error: "duplicate", existing: { name, isLift } });
  });
});
