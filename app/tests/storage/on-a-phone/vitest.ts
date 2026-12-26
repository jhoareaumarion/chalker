// What the storage tests use of Vitest, which does not run on a phone (vite.phone-tests.config.ts). What a test uses
// and is not here is a type error (tsconfig.phone-tests.json, `npm run typecheck`).

type Test = () => Promise<unknown>;

export const tests: { readonly name: string; readonly run: Test }[] = [];
let group = "";

export function describe(name: string, define: () => void) {
  group = `${name}: `;
  define();
  group = "";
}

/** A phone gives a test no time limit. */
export const it = (name: string, run: Test, _timeout?: number) => tests.push({ name: group + name, run });

/** Same type, same properties, same values. */
function same(a: unknown, b: unknown): boolean {
  if (Object.is(a, b)) return true;
  if (typeof a !== "object" || typeof b !== "object" || a === null || b === null) return false;
  if (Object.getPrototypeOf(a) !== Object.getPrototypeOf(b)) return false;
  const [one, other] = [a, b] as Record<string, unknown>[];
  const keys = Object.keys(a);
  return (
    keys.length === Object.keys(b).length &&
    keys.every((key) => Object.hasOwn(b, key) && same(one?.[key], other?.[key]))
  );
}

/** Has at least these properties, at every depth; a list has the same length. */
function includes(actual: unknown, expected: unknown): boolean {
  const list = Array.isArray(expected);
  if (
    !list &&
    (typeof expected !== "object" || expected === null || Object.getPrototypeOf(expected) !== Object.prototype)
  )
    return same(actual, expected);
  if (typeof actual !== "object" || actual === null) return false;
  if (list && (!Array.isArray(actual) || actual.length !== expected.length)) return false;
  return Object.entries(expected as object).every(
    ([key, value]) => Object.hasOwn(actual, key) && includes((actual as Record<string, unknown>)[key], value),
  );
}

const show = (value: unknown) =>
  String(JSON.stringify(value, (_, v) => (typeof v === "bigint" ? `${v}n` : v))).slice(0, 600);

export function expect(actual: unknown) {
  const check = (ok: boolean, expected: unknown) => {
    if (!ok) throw new Error(`Expected ${show(expected)}, got ${show(actual)}`);
  };
  return {
    toBe: (expected: unknown) => check(Object.is(actual, expected), expected),
    toEqual: (expected: unknown) => check(same(actual, expected), expected),
    toMatchObject: (expected: object) => check(includes(actual, expected), expected),
    toBeNull: () => check(actual === null, null),
    not: { toBeNull: () => check(actual !== null, "not null") },
    toBeGreaterThan: (than: number) => check((actual as number) > than, `more than ${than}`),
    resolves: { toBe: async (expected: unknown) => expect(await actual).toBe(expected) },
    rejects: {
      /** An error of this class, or whose message has these words. */
      async toThrow(sought: string | (new (...values: never[]) => Error) = Error) {
        const error = await (actual as Promise<unknown>).then(
          () => null,
          (reason: unknown) => reason,
        );
        const found = typeof sought === "string" ? String(error).includes(sought) : error instanceof sought;
        if (!found) throw new Error(`Expected ${typeof sought === "string" ? sought : sought.name}, got ${error}`);
      },
    },
  };
}
