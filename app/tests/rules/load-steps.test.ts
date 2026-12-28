import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { type LoadKind, loadStepsMaxReps, loadStepsNext, loadStepsRoundBarbell } from "../../src/rules/load-steps";
import { PRESCRIPTION_BASE, PRESCRIPTION_POWER, PRESCRIPTION_STRENGTH } from "../../src/rules/renfo-planner";

const bar: LoadKind = { bell: null, barbell: true };
const dumbbell: LoadKind = { bell: "dumbbell", barbell: false };
const kettlebell: LoadKind = { bell: "kettlebell", barbell: false };
const other: LoadKind = { bell: null, barbell: false };

const next = (kg: number, way: -1 | 1, kind: LoadKind, asSite?: boolean) =>
  Number(loadStepsNext(Decimal.of(String(kg)), way, kind, asSite).toString());

describe("a step of load, in the app (ADR 0075)", () => {
  it.each([
    [60, 62.5],
    [72.5, 75],
    [75, 80],
    [80, 85],
  ])("takes a barbell from %d up to %d kg", (from, to) => {
    expect(next(from, 1, bar)).toBe(to);
  });

  it.each([
    [80, 75],
    [77.5, 72.5],
    [75, 72.5],
    [60, 57.5],
    [21, 20],
    [20, 20],
    [15, 15],
  ])("takes a barbell from %d down to %d kg", (from, to) => {
    expect(next(from, -1, bar)).toBe(to);
  });

  it("goes to the next standard bell, and stays at the last one", () => {
    expect(next(10, 1, dumbbell)).toBe(12.5);
    expect(next(24, 1, kettlebell)).toBe(32);
    expect(next(32, 1, kettlebell)).toBe(32);
  });

  it("is of 5 kg for the site, whatever the bar", () => {
    expect(next(60, 1, bar, true)).toBe(65);
    expect(next(60, -1, bar, true)).toBe(55);
    expect(next(60, 1, other, true)).toBe(62.5);
  });
});

describe("the first load of a barbell", () => {
  it.each([
    [42.5, 42.5],
    [43.7, 42.5],
    [43.75, 45],
    [74.9, 75],
    [77.4, 75],
    [77.5, 80],
  ])("rounds %d to %d kg", (from, to) => {
    expect(Number(loadStepsRoundBarbell(Decimal.of(String(from))).toString())).toBe(to);
  });

  it("is to the nearest 5 kg for the site", () => {
    expect(Number(loadStepsRoundBarbell(Decimal.of("42.5"), true).toString())).toBe(45);
  });
});

describe("the top of the target", () => {
  const top = (kg: number, kind: LoadKind, prescription = PRESCRIPTION_BASE, asSite?: boolean) =>
    loadStepsMaxReps(prescription, Decimal.of(String(kg)), kind, asSite);

  it("is 20 in base when the next load is over 10 % heavier", () => {
    expect(top(17.5, dumbbell)).toBe(20);
    expect(top(24, kettlebell)).toBe(20);
    expect(top(22.5, bar)).toBe(20);
  });

  it("is 15 in base when it is not, or when there is none", () => {
    expect(top(25, bar)).toBe(15);
    expect(top(60, bar)).toBe(15);
    expect(top(32, kettlebell)).toBe(15);
  });

  it("does not change in strength, in power nor for the site", () => {
    expect(top(10, dumbbell, PRESCRIPTION_STRENGTH)).toBe(6);
    expect(top(10, dumbbell, PRESCRIPTION_POWER)).toBe(3);
    expect(top(10, dumbbell, PRESCRIPTION_BASE, true)).toBe(15);
  });
});
