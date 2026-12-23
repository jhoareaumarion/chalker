import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";

// Runs the rules of the app on the cases that the C# rules wrote (comparison/), and expects the same results.
// How to add a subject: docs/how-to/port-a-rule-to-the-app.md.

const files = import.meta.glob<string>("../../../comparison/cases/*.json", {
  query: "?raw",
  import: "default",
  eager: true,
});

export const subjects = Object.keys(files).map((path) => path.replace(/^.*\/|\.json$/g, ""));

/** How far apart two results may be when they come from Math.exp, Math.log or Math.pow: the last bits differ. */
const TOLERANCE = 1e-12;

interface Case {
  name: string;
  input: unknown;
  expected: unknown;
}

/**
 * One test per case of a subject: `rule` receives the input and gives what the C# gave. Everything must be the same,
 * `null` included. `approximate` names the only properties of the results whose numbers may differ, by TOLERANCE.
 */
export function compare<Input>(
  subject: string,
  rule: (input: Input) => unknown,
  { approximate = [] }: { approximate?: readonly string[] } = {},
) {
  describe(`${subject}, as the C#`, () => {
    for (const { name, input, expected } of cases(subject)) {
      it(name, () => {
        expect(rule(read(input) as Input)).toStrictEqual(read(expected, approximate));
      });
    }
  });
}

/** The cases of a subject, as the C# wrote them. */
function cases(subject: string): Case[] {
  const text = files[`../../../comparison/cases/${subject}.json`];
  if (text === undefined) throw new Error(`comparison/cases/${subject}.json does not exist`);
  return JSON.parse(text) as Case[];
}

/** The inputs of a subject by the names of its cases: what the C# made up is not made up twice (made-up.ts). */
export const inputs = (subject: string): ReadonlyMap<string, unknown> =>
  new Map(cases(subject).map(({ name, input }) => [name, read(input)]));

/** Turns what JSON cannot hold back into what the rules use: see Ids.cs. */
export function read(json: unknown, approximate: readonly string[] = [], near = false): unknown {
  if (typeof json === "number" && near) return closeTo(json);
  if (Array.isArray(json)) return json.map((item) => read(item, approximate, near));
  if (typeof json !== "object" || json === null) return json;
  if ("decimal" in json && typeof json.decimal === "string") {
    const value = Decimal.of(json.decimal);
    return near ? closeTo(Number(json.decimal)) : value;
  }
  if ("newId" in json) return expect.any(String);
  return Object.fromEntries(
    Object.entries(json).map(([key, value]) => [key, read(value, approximate, near || approximate.includes(key))]),
  );
}

/** Equals a number, or a decimal, within TOLERANCE of this one. */
function closeTo(expected: number) {
  return {
    asymmetricMatch: (actual: unknown) => {
      const value = actual instanceof Decimal ? Number(actual.toString()) : actual;
      return typeof value === "number" && Math.abs(value - expected) <= TOLERANCE * Math.abs(expected);
    },
    toString: () => `about ${expected}`,
  };
}
