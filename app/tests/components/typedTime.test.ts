import { describe, expect, it } from "vitest";
import { carried, timeOfDigits } from "../../src/components/typedTime";

describe("a time typed as digits", () => {
  it.each([
    ["", ""],
    ["1", "0:01"],
    ["0:013", "0:13"],
    ["0:134", "1:34"],
    ["1:342", "13:42"],
    ["1234567", "123:45"],
    ["abc", ""],
  ])("reads %s as %s", (typed, time) => {
    expect(timeOfDigits(typed)).toBe(time);
  });

  it.each([
    ["1:75", "2:15"],
    ["13:42", "13:42"],
    ["", ""],
  ])("is %s, then %s once the field is left", (typed, time) => {
    expect(carried(typed)).toBe(time);
  });
});
