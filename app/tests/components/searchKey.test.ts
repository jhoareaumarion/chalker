import { expect, it } from "vitest";
import { searchKey } from "../../src/components/searchKey";

it("compares without accents, spaces, hyphens or capitals", () => {
  expect(searchKey("Épaulé-jeté")).toBe(searchKey("epaule jete"));
  expect(searchKey("Pull-up")).toBe("pullup");
});
