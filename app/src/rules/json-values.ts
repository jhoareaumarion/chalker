// What a brand answers is JSON that nothing guarantees: a value that is not of the kind expected is null.

/** The JSON of a text; undefined when it is not JSON, since null is JSON. */
export function jsonOf(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    return undefined;
  }
}

export type JsonObject = Readonly<Record<string, unknown>>;

export const jsonObject = (value: unknown): JsonObject | null =>
  typeof value === "object" && value !== null && !Array.isArray(value) ? (value as JsonObject) : null;

export const jsonList = (value: unknown): readonly unknown[] | null => (Array.isArray(value) ? value : null);

export const jsonText = (value: unknown): string | null => (typeof value === "string" ? value : null);

export const jsonNumber = (value: unknown): number | null =>
  typeof value === "number" && Number.isFinite(value) ? value : null;

/** Whether two values are the same JSON, whatever the order of the names. */
export function jsonSame(a: unknown, b: unknown): boolean {
  if (Array.isArray(a) || Array.isArray(b)) {
    return Array.isArray(a) && Array.isArray(b) && a.length === b.length && a.every((item, i) => jsonSame(item, b[i]));
  }
  const [left, right] = [jsonObject(a), jsonObject(b)];
  if (left === null || right === null) return a === b;
  const names = Object.keys(left);
  return (
    names.length === Object.keys(right).length &&
    names.every((name) => Object.hasOwn(right, name) && jsonSame(left[name], right[name]))
  );
}
