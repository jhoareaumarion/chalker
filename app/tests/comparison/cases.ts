import { Decimal } from "../../src/rules/decimal";

// Reads the cases that the C# rules wrote (comparison/). No import of Vitest: the tests on a phone read them too
// (vite.phone-tests.config.ts).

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

/** The cases of a subject, as the C# wrote them. */
export function cases(subject: string): Case[] {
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
  if ("newId" in json) return anyId;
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

/** Equals any id that the rule made up: an asymmetric matcher, as `closeTo`. */
const anyId = {
  asymmetricMatch: (actual: unknown) => typeof actual === "string",
  toString: () => "a new id",
};
