import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { read, subjects } from "./compare";

const tests = Object.values(
  import.meta.glob<string>("../rules/*.test.ts", { query: "?raw", import: "default", eager: true }),
);

it("every subject the C# writes is compared", () => {
  expect(subjects).not.toHaveLength(0);
  expect(subjects.filter((subject) => !tests.some((test) => test.includes(`compare("${subject}"`)))).toEqual([]);
});

it("a decimal, a null or a number that differs is seen", () => {
  expect({ load: Decimal.of("102.5") }).toStrictEqual(read({ load: { decimal: "102.5" } }));
  expect({ load: Decimal.of("102.50001") }).not.toStrictEqual(read({ load: { decimal: "102.5" } }));
  expect({ load: 102.5 }).not.toStrictEqual(read({ load: { decimal: "102.5" } }));
  expect({ load: undefined }).not.toStrictEqual(read({ load: null }));
  expect({ load: 1.0000000000000002 }).not.toStrictEqual(read({ load: 1 }));
});

it("only the results named as approximate have a tolerance, a small one", () => {
  const expected = read({ gap: { days: [0.3, { decimal: "0.3" }] }, load: 0.3 }, ["gap"]);
  const near = 0.1 + 0.2;
  expect({ gap: { days: [near, Decimal.of("0.3000000000000001")] }, load: 0.3 }).toStrictEqual(expected);
  expect({ gap: { days: [0.3, Decimal.of("0.3")] }, load: near }).not.toStrictEqual(expected);
  expect({ gap: { days: [0.3000001, Decimal.of("0.3")] }, load: 0.3 }).not.toStrictEqual(expected);
});

it("an id that the rule made may be any text", () => {
  expect({ id: "0193" }).toStrictEqual(read({ id: { newId: true } }));
  expect({ id: null }).not.toStrictEqual(read({ id: { newId: true } }));
});
