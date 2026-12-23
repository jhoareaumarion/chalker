import { expect, it } from "vitest";
import { boardNameRulesParse } from "../../src/rules/board-name-rules";
import { InvalidCatalogueError } from "../../src/rules/seed-file";

// BoardNameRules is a class of Chalker.Web, which the comparison does not reference: its checks are tested here.

const file = (leadingPatterns: string[], removePatterns: string[], more: object = {}) =>
  JSON.stringify({ leadingPatterns, removePatterns, trailingParentheses: true, ...more });

it("the rules are anchored and ignore case", () => {
  const { leading, remove } = boardNameRulesParse(file(["max"], ["\\d+ kg"]));
  expect(leading.map((r) => " MAX  Row max".replace(r, ""))).toStrictEqual(["Row max"]);
  expect(remove.map((r) => "Row 20 KG and 30 kg".replace(r, "_"))).toStrictEqual(["Row _ and _"]);
});

it.each([
  ["an empty pattern", file([""], [])],
  ["a pattern that does not compile", file([], ["(unclosed"])],
  ["a pattern that matches the empty text", file([], ["x*"])],
  ["a leading pattern that matches the empty text", file(["x?"], [])],
  ["an unknown property", file([], [], { other: 1 })],
  ["a missing list", JSON.stringify({ leadingPatterns: [], trailingParentheses: true })],
  ["no rule", "null"],
])("%s is refused", (_, json) => {
  expect(() => boardNameRulesParse(json)).toThrow(InvalidCatalogueError);
});
