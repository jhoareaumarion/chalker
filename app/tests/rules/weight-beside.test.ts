import { describe, expect, it } from "vitest";
import { type BodyWeight, bodyWeightTyped } from "../../src/rules/body-weight";
import { addDays, type Day } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { liftBestRatio, liftWeightCurve, progressOf, weightBesideLoad } from "../../src/rules/weight-beside";
import { weightOfDayOf } from "../../src/rules/weight-of-day";
import { newId, record } from "../comparison/made-up";

// Not compared with the C#: WeightBeside.cs and the pages of the records read their request and their database. The lifts
// that « Progrès » shows are (progress-lifts.test.ts).

const TODAY = "2026-12-22";

const ago = (days: number): Day => addDays(TODAY, -days);

const now = { instant: new Date("2026-12-22T07:30:00Z"), day: TODAY, time: "08:30:00" };

const weight = (kg: number, daysAgo: number): BodyWeight =>
  bodyWeightTyped({ weightKg: Decimal.of(kg), measuredOn: ago(daysAgo) }, now, newId);

const squat = (loadKg: number, daysAgo: number, reps = 1) => record("Back squat", reps, loadKg, ago(daysAgo));

it("shows the weight unless the athlete hid it, or has none", () => {
  expect(weightBesideLoad([weight(80, 0)], true)).not.toBeNull();
  expect(weightBesideLoad([weight(80, 0)], false)).toBeNull();
  expect(weightBesideLoad([], true)).toBeNull();
});

describe("the best ratio of a lift", () => {
  const weights = weightOfDayOf([weight(80, 100), weight(70, 50), weight(84, 20)]);

  it("is named when the PR has a lower one, or none", () => {
    const [pr, lighter] = [squat(140, 100), squat(133, 50)];
    expect(liftBestRatio([pr, lighter], weights)).toEqual({ record: lighter, ratio: Decimal.of("1.9") });
    expect(liftBestRatio([squat(150, 300), lighter], weights)?.record).toBe(lighter);
  });

  it("is not named when the PR has it, or as good a one", () => {
    expect(liftBestRatio([squat(140, 50), squat(130, 100)], weights)).toBeNull();
    expect(liftBestRatio([squat(147, 20), squat(140, 100)], weights)).toBeNull();
    expect(liftBestRatio([squat(140, 300)], weights)).toBeNull();
    expect(liftBestRatio([], weights)).toBeNull();
  });

  it("is the heaviest of equal ones, then the latest", () => {
    const [pr, heavy, light] = [squat(200, 300), squat(168, 20), squat(160, 100)];
    expect(liftBestRatio([pr, light, heavy], weights)?.record).toBe(heavy);
    const more = weightOfDayOf([weight(80, 100), weight(84, 200), weight(80, 50)]);
    expect(liftBestRatio([pr, light, squat(168, 200)], more)?.record.performedOn).toBe(ago(200));
    expect(liftBestRatio([pr, light, squat(160, 50)], more)?.record.performedOn).toBe(ago(50));
  });
});

it("draws the weight from a week before the first record that has one", () => {
  const weights = weightOfDayOf([weight(79, 18), weight(78, 13), weight(80, 10), weight(81, 2)]);
  const curve = liftWeightCurve([squat(120, 0), squat(100, 200), squat(110, 5)], weights, TODAY);
  // The first one is 5 days ago; the weight of 10 days ago counts until 4 days ago, the one of 2 days ago from then on.
  expect(curve.map((c) => c.day)).toEqual([11, 10, 9, 8, 7, 6, 5, 4, 2, 1, 0].map(ago));
  expect(liftWeightCurve([squat(100, 200)], weights, TODAY)).toEqual([]);
});

describe("the progress", () => {
  const weights = weightOfDayOf([weight(80, 100), weight(70, 50), weight(75, 0)]);

  it("draws the ratios of each rep count, oldest first, then lightest first", () => {
    const records = [squat(130, 0), squat(120, 100), squat(115, 0), squat(100, 50, 5), squat(110, 300)];
    const { cards, days, curve } = progressOf([...records, record("Deadlift", 1, 150, ago(0))], weights);
    expect(cards).toHaveLength(1);
    expect(
      cards[0]?.series.map(({ reps, lines }) => [
        reps,
        lines.map((l) => [l.record.loadKg.toString(), l.weightKg.toString(), l.ratio.toString()]),
      ]),
    ).toEqual([
      [
        1,
        [
          ["120", "80", "1.5"],
          ["115", "75", "1.53"],
          ["130", "75", "1.73"],
        ],
      ],
      [5, [["100", "70", "1.43"]]],
    ]);
    expect(days.map(({ day, kg }) => [day, kg.toString()])).toEqual([
      [ago(100), "80"],
      [ago(50), "70"],
      [ago(0), "75"],
    ]);
    expect([curve[0]?.day, curve.at(-1)?.day]).toEqual([ago(100), ago(0)]);
  });

  it("is empty without two records of a lift that have a ratio", () => {
    expect(progressOf([squat(130, 0), squat(110, 300)], weights)).toEqual({ cards: [], days: [], curve: [] });
  });
});
