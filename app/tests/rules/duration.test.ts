import { expect, it } from "vitest";
import { durationMinutes, durationOpensOn } from "../../src/rules/duration";

// The page of the site needs its database, so these rules are not compared with the C#. Its limits are: session-limits.

it.each([
  [null, 60],
  [0, 1],
  [1, 1],
  [52, 52],
  [240, 240],
  [300, 240],
])("opens on the minutes that count: %s", (minutes, shown) => {
  expect(durationOpensOn(minutes)).toBe(shown);
});

it.each([
  ["1", 1],
  [" 52 ", 52],
  ["052", 52],
  ["240", 240],
  ["0", null],
  ["241", null],
  ["-5", null],
  ["7.5", null],
  ["1h", null],
  ["", null],
  [null, null],
])("reads whole minutes from 1 to 240: %s", (typed, minutes) => {
  expect(durationMinutes(typed)).toBe(minutes);
});
