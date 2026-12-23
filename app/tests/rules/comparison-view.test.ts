import { describe, expect, it } from "vitest";
import { benchmarkAttemptOf, type ComparisonViewWords, comparisonViewsOf } from "../../src/rules/comparison-view";
import type { ForTimePart } from "../../src/rules/session";
import { benchmarkCatalogue, forTime, line, movements, quantity, session } from "../comparison/made-up";
import { quantityText } from "./part-text-written";

// The pages that read the database: `BenchmarkAttempt.Of` and `Detail.Compare`, which the comparison cannot call.

const words: ComparisonViewWords = { line: () => "", quantity: quantityText };

const fran = (timeSeconds: number, more: Partial<ForTimePart> = {}) =>
  forTime(720, [line("Thruster", [21, 15, 9], [quantity("kg", 43)]), line("Pull-up", [21, 15, 9])], {
    outcome: "finished",
    timeSeconds,
    benchmarkKey: "fran",
    benchmarkVersion: "rx",
    ...more,
  });

describe("benchmarkAttemptOf", () => {
  it("takes the marked parts of the done sessions, oldest first", () => {
    const later = session("2026-12-10", [fran(300), fran(290)]);
    const earlier = session("2026-12-01", [fran(280, { benchmarkKey: null, benchmarkVersion: null }), fran(310)]);
    const plan = session("2026-12-20", [fran(200)], { isPlanned: true });
    const unversioned = session("2026-12-02", [fran(250, { benchmarkVersion: null })]);

    const found = benchmarkAttemptOf([later, plan, unversioned, earlier]);

    expect(found.map((a) => [a.on, a.part.position])).toStrictEqual([
      ["2026-12-01", 1],
      ["2026-12-10", 0],
      ["2026-12-10", 1],
    ]);
  });
});

describe("comparisonViewsOf", () => {
  const cardsOf = (of: ReturnType<typeof session>, all = [of]) =>
    comparisonViewsOf(of, all, benchmarkCatalogue, "men", movements, words);

  it("gives a card for each attempt of the session, in the order of the parts", () => {
    const before = session("2026-12-01", [fran(300)]);
    const shown = session("2026-12-10", [fran(290), fran(280)]);
    const reversed = { ...shown, parts: shown.parts.toReversed() };

    const cards = cardsOf(reversed, [before, reversed]);

    expect(cards.map((c) => c.partId)).toStrictEqual(shown.parts.map((p) => p.id));
    expect(cards.map((c) => c.rows.length)).toStrictEqual([3, 3]);
  });

  it("gives none for a plan, nor for a part that is not an attempt of a benchmark of the catalogue", () => {
    expect(cardsOf(session("2026-12-20", [fran(200)], { isPlanned: true }))).toStrictEqual([]);
    expect(cardsOf(session("2026-12-10", [fran(200, { benchmarkKey: null })]))).toStrictEqual([]);
    expect(cardsOf(session("2026-12-10", [fran(200, { benchmarkKey: "gone" })]))).toStrictEqual([]);
    expect(cardsOf(session("2026-12-10", [fran(200, { benchmarkVersion: null })]))).toStrictEqual([]);
    expect(cardsOf(session("2026-12-10", [fran(200, { benchmarkKey: "cindy" })]))).toStrictEqual([]);
  });
});
