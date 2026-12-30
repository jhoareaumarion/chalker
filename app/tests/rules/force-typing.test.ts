import { describe, expect, it } from "vitest";
import {
  type ForceTyping,
  forceAllSame,
  forceCanBeSame,
  forceHeavier,
  forceLoadsOf,
  forceSettled,
  forceStartOf,
  forceTopOf,
  forceTypingOf,
  forceWithLoad,
  forceWithMax,
  forceWithMore,
  forceWithPlace,
} from "../../src/rules/force-typing";

// docs/ui-design/mockups/force-max-charges.html, which the C# does not have (ADR 0078).

const EMPTY = forceTypingOf([]);
/** A load typed on a set, from 0, and its field left. */
const typed = (typing: ForceTyping, sets: number, at: number, load: string) =>
  forceSettled(forceWithLoad(typing, sets, at, load), sets);

describe("The max of some sets", () => {
  it("is on the last set, whatever their number, and hides no load for good", () => {
    const max = forceWithMax(EMPTY, 8, "140");
    expect([forceTopOf(max, 8), forceTopOf(max, 3)]).toEqual([7, 2]);
    const some = typed(typed(max, 8, 0, "100"), 8, 5, "130");
    expect(forceLoadsOf(some, 8)).toEqual(["100", "", "", "", "", "130", "", "140"]);
    expect(forceLoadsOf(some, 3)).toEqual(["100", "", "140"]);
    expect(forceLoadsOf(some, 8)).toEqual(["100", "", "", "", "", "130", "", "140"]);
  });

  it("goes to another set, and the load that it hid comes back", () => {
    const some = typed(forceWithMax(EMPTY, 4, "140"), 4, 1, "120");
    const moved = forceWithPlace(some, 4, 1);
    expect(forceLoadsOf(moved, 4)).toEqual(["", "140", "", ""]);
    expect(forceLoadsOf(forceWithPlace(moved, 4, 3), 4)).toEqual(["", "120", "", "140"]);
    expect(forceWithPlace(moved, 4, 3).at).toBeNull();
  });

  it("is taken by a heavier set, the former one keeping its load, once it is typed", () => {
    const max = forceWithMax(EMPTY, 4, "140");
    const typing = forceWithLoad(max, 4, 1, "150");
    expect(forceTopOf(typing, 4)).toBe(3);
    const settled = forceSettled(typing, 4);
    expect([forceTopOf(settled, 4), settled.max]).toEqual([1, "150"]);
    expect(forceLoadsOf(settled, 4)).toEqual(["", "150", "", "140"]);
    // Nothing is heavier: the same object, which changes nothing.
    expect(forceSettled(settled, 4)).toBe(settled);
  });

  it("goes to the last set when it is typed after a first load", () => {
    const first = typed(EMPTY, 8, 0, "100");
    expect(first.max).toBe("100");
    const max = forceWithMax(forceWithMax(first, 8, "1"), 8, "140");
    expect(forceLoadsOf(max, 8)).toEqual(["100", "", "", "", "", "", "", "140"]);
    // A place that was chosen is kept.
    const chosen = forceWithMax(forceWithPlace(first, 8, 2), 8, "140");
    expect(forceTopOf(chosen, 8)).toBe(2);
  });

  it("says the set that is heavier than the one typed", () => {
    const some = typed(forceWithMax(EMPTY, 8, "140"), 8, 5, "130");
    expect(forceHeavier(some, 8)).toBeNull();
    expect(forceHeavier(forceWithMax(some, 8, "120"), 8)).toEqual({ set: 5, load: "130" });
    expect(forceHeavier(forceWithMax(some, 8, ""), 8)).toBeNull();
  });

  it("is the load of every set only while no other is given", () => {
    const max = forceWithMax(EMPTY, 3, "100");
    expect(forceCanBeSame(max, 3)).toBe(true);
    expect(forceLoadsOf(forceAllSame(max, 3), 3)).toEqual(["100", "100", "100"]);
    expect(forceCanBeSame(forceAllSame(max, 3), 3)).toBe(false);
    expect([forceCanBeSame(max, 1), forceCanBeSame(EMPTY, 3)]).toEqual([false, false]);
  });
});

describe("The buttons of a set", () => {
  it("start from its load, else from the last one above it", () => {
    expect(["100", "", "120", "", ""].map((_, at, loads) => forceStartOf(loads, at))).toEqual([
      100, 100, 120, 120, 120,
    ]);
    expect(forceStartOf(["", "100"], 0)).toBe(0);
  });

  it("give a load with a comma, 500 kg at most, which can become the max", () => {
    const some = typed(forceWithMax(EMPTY, 4, "140"), 4, 0, "100");
    const more = forceWithMore(some, 4, 2, 2.5);
    expect(more.load).toBe("102,5");
    expect(forceLoadsOf(more.typing, 4)).toEqual(["100", "", "102,5", "140"]);
    const heavy = forceWithMore(typed(EMPTY, 2, 0, "495"), 2, 1, 10);
    expect([heavy.load, forceTopOf(heavy.typing, 2)]).toEqual(["500", 1]);
  });
});

describe("Sets that were saved", () => {
  it.each([
    [["100", "", "120", "140"], null, "140"],
    [["100", "140", "130"], 1, "140"],
    [["100", "100", "100"], null, "100"],
    [["", "", ""], null, ""],
    [["0", "", ""], 0, "0"],
  ])("%j have their max at %s", (loads, at, max) => {
    const typing = forceTypingOf(loads);
    expect([typing.at, typing.max]).toEqual([at, max]);
    expect(forceLoadsOf(typing, loads.length)).toEqual(loads);
  });
});
