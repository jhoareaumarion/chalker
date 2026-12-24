import { describe, expect, it } from "vitest";
import type { Session } from "../../src/rules/session";
import {
  sessionListDay,
  sessionListOpened,
  sessionListPages,
  sessionRowAsksRating,
  sessionRowDifferencesOf,
  sessionRowDuration,
  sessionRowIsDue,
  sessionRowIsModified,
  sessionRowLoad,
  sessionRowName,
  sessionRowScores,
  sessionRowsOf,
} from "../../src/rules/session-rows";
import type { Workout } from "../../src/rules/workout";
import { partWords } from "../../src/screens/sessions/words";
import { compare } from "../comparison/compare";
import {
  accessory,
  amrap,
  benchmarkCatalogue,
  emom,
  forTime,
  freeForm,
  line,
  movementCatalogue,
  movements,
  quantity,
  record,
  session,
  set,
  strength,
} from "../comparison/made-up";

const data = {
  movements,
  records: [],
  catalogue: movementCatalogue,
  benchmarks: benchmarkCatalogue,
  sex: "men",
  workouts: [],
} as const;

const rowOf = (of: Session, more: Partial<Parameters<typeof sessionRowsOf>[1]> = {}) => {
  const [row] = sessionRowsOf([of], { ...data, ...more });
  if (!row) throw new Error("No row");
  return row;
};

compare("session-rows", (input: { rows: number[] } | { session: Session; today: string; watch: Workout | null }) => {
  if ("rows" in input) return input.rows.map(sessionListPages);
  const { session, today, watch } = input;
  const row = { ...rowOf(session), watch };
  return {
    name: sessionRowName(row, movements, partWords),
    asksRating: sessionRowAsksRating(row, today),
    isDue: sessionRowIsDue(row, today),
    duration: sessionRowDuration(row),
    load: sessionRowLoad(row),
  };
});

// `IndexModel.Of` reads the database and _ScoreBand.cshtml is a page: the comparison cannot call them.

describe("sessionRowsOf", () => {
  const fran = (kg: number) =>
    forTime(720, [line("Thruster", [21, 15, 9], [quantity("kg", kg)]), line("Pull-up", [21, 15, 9])], {
      outcome: "finished",
      timeSeconds: 300,
      benchmarkKey: "fran",
      benchmarkVersion: "rx",
    });

  it("puts the parts in order, and finds the workout linked to the session", () => {
    const shown = session("2026-12-10", [freeForm("Un"), freeForm("Deux")]);
    const linked = { sessionId: shown.id } as Workout;
    const row = rowOf(
      { ...shown, parts: shown.parts.toReversed() },
      { workouts: [{ sessionId: null } as Workout, linked] },
    );
    expect(row.parts.map((p) => p.description)).toStrictEqual(["Un", "Deux"]);
    expect(row.watch).toBe(linked);
  });

  it("gives the 1RM of its day, and the sets that made a PR", () => {
    const back = set("Back squat", 5, 100);
    const done = session("2026-12-10", [strength([back])]);
    const records = [
      record("Back squat", 1, 120, "2026-12-01"),
      record("Back squat", 1, 130, "2026-12-11"),
      record("Back squat", 5, 100, "2026-12-10", { sessionId: done.id }),
    ];
    const row = rowOf(done, { records });
    expect(row.maxes[back.movementId]?.max.loadKg.toString()).toBe("120");
    expect([...row.prSets]).toStrictEqual([back.id]);
    expect([...rowOf({ ...done, isPlanned: true }, { records }).prSets]).toStrictEqual([]);
  });

  it("says what an attempt of a benchmark changes", () => {
    const asPrescribed = rowOf(session("2026-12-10", [fran(43), freeForm("Footing")]));
    expect(asPrescribed.parts.map((p) => sessionRowDifferencesOf(asPrescribed, p))).toStrictEqual([[], null]);
    expect(sessionRowIsModified(asPrescribed)).toBe(false);
    expect(sessionRowIsModified(rowOf(session("2026-12-10", [fran(35)])))).toBe(true);
    expect(sessionRowIsModified(rowOf(session("2026-12-10", [fran(35)], { isPlanned: true })))).toBe(false);
  });
});

describe("sessionRowScores", () => {
  it("gives the results of the WODs and the Force parts, in order", () => {
    const row = rowOf(
      session("2026-12-10", [
        strength([set("Back squat", 5, 100), set("Back squat", 3, 110), set("Deadlift", 5, 120)]),
        amrap(720, [line("Burpee", [10])], { rounds: 5, extraReps: 3 }),
        accessory([line("Ring row", [8])]),
        forTime(720, [line("Burpee", [10])], { outcome: "finished", timeSeconds: 312 }),
        emom(60, 10, [line("Burpee", [5])], { totalReps: null }),
        freeForm("Footing"),
      ]),
    );
    expect(sessionRowScores(row, movements, partWords)).toStrictEqual([
      { part: "Force 20′", lines: ["Back squat 110 kg", "Deadlift 120 kg"] },
      { part: "AMRAP 12′", lines: ["5t + 3"] },
      { part: "For Time · cap 12′", lines: ["5:12"] },
    ]);
    expect(sessionRowScores({ ...row, session: { ...row.session, isPlanned: true } }, movements, partWords)).toEqual(
      [],
    );
  });
});

describe("the list", () => {
  it("reaches past the plans of later days", () => {
    const later = Array.from({ length: 20 }, () => "2026-12-24");
    expect(sessionListOpened([], "2026-12-23")).toBe(20);
    expect(sessionListOpened([...later.slice(1), "2026-12-23"], "2026-12-23")).toBe(20);
    expect(sessionListOpened([...later, "2026-12-23"], "2026-12-23")).toBe(40);
  });

  it("heads the sessions of a day, with its year when it is another", () => {
    expect(sessionListDay("2026-12-23", "2026-12-23")).toBe("mer. 23 déc.");
    expect(sessionListDay("2026-12-22", "2026-12-23")).toBe("Mardi 22 déc.");
    expect(sessionListDay("2025-12-22", "2026-12-23")).toBe("Lundi 22 déc. 2025");
  });
});
