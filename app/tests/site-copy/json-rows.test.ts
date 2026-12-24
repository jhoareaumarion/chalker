import { expect, it } from "vitest";
import { CutError, type JsonRow, jsonRows } from "../../src/site-copy/json-rows";
import { exportText } from "./made-up-site";

async function* cut(text: string, size: number) {
  for (let at = 0; at < text.length; at += size) yield text.slice(at, at + size);
}

async function read(text: string, size = text.length || 1): Promise<Record<string, unknown>> {
  const all: Record<string, unknown> = {};
  for await (const { name, kind, value } of jsonRows(cut(text, size))) {
    if (kind === "row") (all[name] as unknown[]).push(value);
    else all[name] = kind === "list" ? [] : value;
  }
  return all;
}

const tricky = `{ "a" : "x\\\\", "b\\"c": [ ], "c": [1, "],\\"}", {"d": [[2], {}]} , null, []],"e":{"f":[1,{"g":"}"}]} ,
  "h": -1.5e3, "i": "é\\u00e9💪", "j": [{}] }\n`;

it("gives what JSON.parse does, wherever the text is cut", async () => {
  for (const size of [1, 2, 3, 7, 1000]) expect(await read(tricky, size)).toEqual(JSON.parse(tricky));
  for (const size of [1, 64, 5000]) expect(await read(exportText, size)).toEqual(JSON.parse(exportText));
  expect(await read("{}")).toEqual({});
});

it("says that a document does not end, wherever it stops", async () => {
  const text = tricky.trimEnd();
  for (let end = 1; end < text.length; end++) await expect(read(text.slice(0, end), 5)).rejects.toThrow(CutError);
  await expect(read("")).rejects.toThrow(CutError);
});

it("refuses what is not a document", async () => {
  for (const text of [
    "<!doctype html><p>Bonjour</p>",
    "[1]",
    "null",
    '{"a":1}{"b":2}',
    '{"a":nothing}',
    "{a:1}",
    '{"a":1[2]}',
  ]) {
    await expect(read(text)).rejects.toThrow(SyntaxError);
  }
});

it("asks for the next piece only once the rows of this one are read", async () => {
  let asked = 0;
  async function* pieces() {
    for (const piece of ['{"a":[1,2,', "3,4]", "}"]) {
      asked++;
      yield piece;
    }
  }
  const rows: AsyncIterator<JsonRow> = jsonRows(pieces())[Symbol.asyncIterator]();
  for (let row = 0; row < 3; row++) await rows.next();
  expect(asked).toBe(1);
});
