import { describe, expect, it } from "vitest";
import { expect as onAPhone } from "./vitest";

// The matchers of the runner of the phone that could pass whatever they are given.

describe("the runner of the tests on a phone", () => {
  const homelab = { on: true, made: 2, last: { days: [1, 2] } };

  it("matches an object that has at least these properties", () => {
    onAPhone(homelab).toMatchObject({ on: true, last: { days: [1, 2] } });
    for (const other of [{ on: false }, { key: undefined }, { last: { days: [1] } }, { last: null }])
      expect(() => onAPhone(homelab).toMatchObject(other)).toThrow("Expected");
  });

  it("tells null from what is not", () => {
    onAPhone(null).toBeNull();
    onAPhone(undefined).not.toBeNull();
    expect(() => onAPhone(0).toBeNull()).toThrow("Expected");
    expect(() => onAPhone(null).not.toBeNull()).toThrow("Expected");
  });
});
