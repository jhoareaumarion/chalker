import { describe, expect, it } from "vitest";
import type { SessionPart } from "../../src/rules/session";
import { type SessionPartView, sessionPartViewOf } from "../../src/rules/session-part-view";
import { sessionRowDifferencesOf, sessionRowsOf } from "../../src/rules/session-rows";
import { partWords } from "../../src/screens/sessions/words";
import {
  accessory,
  amrap,
  benchmarkCatalogue,
  emom,
  forTime,
  freeForm,
  type LoadedSet,
  line,
  movementCatalogue,
  movements,
  quantity,
  record,
  session,
  set,
  strength,
} from "../comparison/made-up";

// _CardPart.cshtml is a page: the comparison cannot call it. What it is made of is compared (part-texts).

/** The part as its session shows it; the sets of `prs` made a record. */
function viewOf(part: SessionPart, prs: readonly string[] = []) {
  const records = [record("Back squat", 1, 120, "2026-12-01"), record("Clean and jerk", 1, 80, "2026-12-01")];
  const done = session("2026-12-10", [part]);
  const data = { movements, records, catalogue: movementCatalogue, benchmarks: benchmarkCatalogue, workouts: [] };
  const [row] = sessionRowsOf([done], { ...data, sex: "men" });
  if (!row) throw new Error("No row");
  return sessionPartViewOf(partWords, part, movements, row.maxes, new Set(prs), sessionRowDifferencesOf(row, part));
}

const textOf = ({ groups }: SessionPartView) =>
  groups.map(({ heading, written, lines }) => ({
    heading,
    written,
    lines: lines.map(({ line: { pieces } }) => pieces.map(({ text }) => text).join("")),
  }));

describe("sessionPartViewOf", () => {
  it("shows the sets of each lift against its 1RM, but for the one that failed", () => {
    const [first, second] = [set("Back squat", 5, 100), set("Back squat", 5, 100)];
    const part = strength([first, second, set("Back squat", 1, 125, { failed: true }), set("Snatch", 3, 50)]);
    const { lifts, groups } = viewOf(part, [second.id]);
    expect(groups).toEqual([]);
    expect(
      lifts.map(({ name, max, sets }) => ({
        name,
        max: max?.max.loadKg.toString(),
        sets: sets.map(({ text, isPr, failed, effort }) => [text, isPr, failed, effort?.percent ?? null]),
      })),
    ).toEqual([
      {
        name: "Back squat",
        max: "120",
        sets: [
          ["2 × 5 @ 100 kg", true, false, 83],
          ["1 × 1 @ 125 kg", false, true, null],
        ],
      },
      expect.objectContaining({ name: "Snatch" }),
    ]);
  });

  it("puts what was written in words before the lines", () => {
    expect(textOf(viewOf(freeForm(" Footing \n\n 5 km ")))).toEqual([
      { heading: null, written: ["Footing", "5 km"], lines: [] },
    ]);
    expect(viewOf(freeForm("\n"))).toEqual({ lifts: [], written: [], groups: [], removed: [] });
    const part = { ...amrap(720, [line("Burpee", [10])]), description: "En équipe" };
    expect(textOf(viewOf(part))).toEqual([{ heading: null, written: ["En équipe"], lines: ["10 Burpee"] }]);
  });

  it("gives its own heading to the buy-in and to the rounds after it", () => {
    const run = line("Run", [null], [quantity("m", 400)], { isBuyIn: true });
    const part = { ...amrap(720, [run, line("Burpee", [10])]), description: "En équipe" };
    expect(textOf(viewOf(part))).toEqual([
      { heading: "Buy-in", written: [], lines: ["Run – 400 m"] },
      { heading: "Un tour", written: ["En équipe"], lines: ["10 Burpee"] },
    ]);
  });

  it("gives its rounds to each block, and what was written before them all", () => {
    const part = forTime(720, [line("Burpee", [10]), line("Air squat", [20], [], { block: 1 })], {
      blockRounds: [3, 1],
      description: "Léger",
    });
    const view = viewOf(part);
    expect(view.written).toEqual(["Léger"]);
    expect(textOf(view).map(({ written, lines }) => [written, lines])).toEqual([
      [[], ["10 Burpee"]],
      [[], ["20 Air squat"]],
    ]);
    expect(view.groups[0]?.heading).toContain("3");
  });

  it("compares the loads of a line with the 1RM of its lift, each with its record", () => {
    const sets = line("Clean and jerk", [5], [quantity("kg", 60)]).concat(
      line("Clean and jerk", [3], [quantity("kg", 70)]),
    );
    const [, best] = sets;
    const [cleans, burpees] = viewOf(accessory([sets, line("Burpee", [10])]), [best?.id ?? ""]).groups[0]?.lines ?? [];
    expect(cleans?.isPr).toBe(true);
    expect(cleans?.efforts?.sets.map(({ text, isPr, effort }) => [text, isPr, effort?.percent])).toEqual([
      ["5 – 60 kg", false, 75],
      ["3 – 70 kg", true, 88],
    ]);
    expect([burpees?.isPr, burpees?.efforts]).toEqual([false, null]);
  });

  it("marks what an attempt changes, and names what it left out", () => {
    const fran = (kg: number, second: readonly ReturnType<typeof line>[]) =>
      forTime(null, [line("Thruster", [21, 15, 9], [quantity("kg", kg)]), ...second], {
        benchmarkKey: "fran",
        benchmarkVersion: "rx",
      });
    const pullUps = line("Pull-up", [21, 15, 9]);
    const lighter = viewOf(fran(35, [pullUps]));
    expect(lighter.groups[0]?.lines[0]?.line).toMatchObject({
      pieces: [{ changed: false }, { text: "35 kg", changed: true }],
      was: [{ key: "value", value: "43 kg" }],
    });
    expect(lighter.groups[0]?.lines[1]?.line.pieces).toEqual([{ text: "21 · 15 · 9 Pull-up", changed: false }]);
    expect([lighter.removed, viewOf(fran(43, [])).removed]).toEqual([[], ["Pull-up"]]);
  });

  it("shows nothing of a part without lines nor words", () => {
    expect(viewOf(emom(60, 10, []))).toEqual({ lifts: [], written: [], groups: [], removed: [] });
  });
});

it("tells each load of the sets that differ, and marks the PR on their line", () => {
  const sets = [70, 85, 90, 95].map((kg) => set("Back squat", 1, kg));
  const [first, unknown, top, failed] = sets as [LoadedSet, LoadedSet, LoadedSet, LoadedSet];
  const part = strength([first, { ...unknown, loadKg: null }, top, { ...failed, failed: true }]);
  const [lift] = viewOf(part, [top.id]).lifts;
  expect(lift?.sets).toEqual([
    {
      text: "4 × 1, max 90 kg",
      isPr: true,
      failed: false,
      effort: expect.objectContaining({ percent: 75 }),
      loads: [
        { text: "70", isMax: false, failed: false },
        { text: null, isMax: false, failed: false },
        { text: "90 kg", isMax: true, failed: false },
        { text: "95 kg", isMax: false, failed: true },
      ],
    },
  ]);
  const [none] = viewOf(strength([{ ...first, loadKg: null }])).lifts;
  expect(none?.sets).toEqual([{ text: "1 × 1", isPr: false, failed: false, effort: null }]);
});
