import { Decimal } from "./decimal";

// How a file of seed/ is read, as System.Text.Json does with the records of the C#: an unknown property is refused, an
// absent one takes its default, and `null` is kept only where the C# can hold it.

/** `InvalidCatalogueException`: the seed file breaks a rule of the data model; the app is not built. */
export class InvalidCatalogueError extends Error {
  readonly errors: readonly string[];

  constructor(catalogue: string, errors: readonly string[]) {
    super(`The ${catalogue} catalogue is invalid:\n${errors.join("\n")}`);
    this.name = "InvalidCatalogueError";
    this.errors = errors;
  }
}

/** The value at `path`, as read; `undefined` for a property that is absent. */
export type Reader<T> = (value: unknown, path: string) => T;

class NotValid extends Error {}

const expected = (path: string, what: string) => new NotValid(`${path || "the file"}: ${what} is expected`);

/** A reference or a nullable value of the C#: absent and `null` are both null. */
export const optional =
  <T>(read: Reader<T>): Reader<T | null> =>
  (value, path) =>
    value === undefined || value === null ? null : read(value, path);

/** A value the C# has a default for: absent takes it, `null` is refused. */
export const withDefault =
  <T>(read: Reader<T>, fallback: T): Reader<T> =>
  (value, path) =>
    value === undefined ? fallback : read(value, path);

export const text: Reader<string> = (value, path) => {
  if (typeof value !== "string") throw expected(path, "a text");
  return value;
};

export const flag: Reader<boolean> = (value, path) => {
  if (typeof value !== "boolean") throw expected(path, "true or false");
  return value;
};

/** An `int`. */
export const whole: Reader<number> = (value, path) => {
  if (typeof value !== "number" || !Number.isInteger(value) || Math.abs(value) > 2147483647) {
    throw expected(path, "a whole number");
  }
  return value;
};

/** A `decimal`: the seed writes none with an exponent. */
export const decimal: Reader<Decimal> = (value, path) => {
  if (typeof value !== "number" || !/^-?\d+(\.\d+)?$/.test(String(value))) throw expected(path, "a number");
  return Decimal.of(String(value));
};

/** An enum written by its name in camelCase, whatever its capitals. */
export const oneOf =
  <T extends string>(names: readonly T[]): Reader<T> =>
  (value, path) => {
    const found = typeof value === "string" ? names.find((n) => n.toLowerCase() === value.toLowerCase()) : undefined;
    if (found === undefined) throw expected(path, `one of ${names.join(", ")}`);
    return found;
  };

export const list =
  <T>(read: Reader<T>): Reader<T[]> =>
  (value, path) => {
    if (!Array.isArray(value)) throw expected(path, "a list");
    return value.map((item, i) => read(item, `${path}[${i}]`));
  };

const isObject = (value: unknown): value is Record<string, unknown> =>
  typeof value === "object" && value !== null && !Array.isArray(value);

/** An object with these properties and no other. */
export const record =
  <T extends object>(properties: { readonly [K in keyof T]: Reader<T[K]> }): Reader<T> =>
  (value, path) => {
    if (!isObject(value)) throw expected(path, "an object");
    const unknown = Object.keys(value).find((key) => !Object.hasOwn(properties, key));
    if (unknown !== undefined) throw new NotValid(`${path || "the file"}: unknown property '${unknown}'`);
    return Object.fromEntries(
      Object.entries<Reader<unknown>>(properties).map(([key, read]) => [
        key,
        read(Object.hasOwn(value, key) ? value[key] : undefined, path ? `${path}.${key}` : key),
      ]),
    ) as T;
  };

/** A dictionary of texts to values. */
export const dictionary =
  <T>(read: Reader<T>): Reader<Readonly<Record<string, T>>> =>
  (value, path) => {
    if (!isObject(value)) throw expected(path, "an object");
    return Object.fromEntries(Object.entries(value).map(([key, item]) => [key, read(item, `${path}.${key}`)]));
  };

/** The whole file, or the one problem that stops the reading. `null` is a file without anything. */
export function readSeedFile<T>(catalogue: string, json: string, read: Reader<T>): T | null {
  try {
    return optional(read)(JSON.parse(json), "");
  } catch (problem) {
    if (!(problem instanceof NotValid) && !(problem instanceof SyntaxError)) throw problem;
    throw new InvalidCatalogueError(catalogue, [`The file is not valid: ${problem.message}`]);
  }
}
