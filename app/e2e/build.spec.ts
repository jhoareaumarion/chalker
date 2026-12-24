import { readdirSync, readFileSync } from "node:fs";
import { expect, test } from "@playwright/test";

/** The files of a directory of app/, with their text. */
function files(directory: string): { name: string; text: string }[] {
  const root = new URL(`../${directory}/`, import.meta.url);
  return readdirSync(root, { recursive: true, withFileTypes: true })
    .filter((entry) => entry.isFile())
    .map((entry) => ({ name: entry.name, text: readFileSync(`${entry.parentPath}/${entry.name}`, "latin1") }));
}

test("the page of examples is not in the built app", () => {
  const marked = (directory: string) =>
    files(directory).filter(({ name, text }) => text.includes("chalker-examples") || name.includes("example"));

  expect(marked("examples")).not.toEqual([]);
  expect(files("dist").map(({ name }) => name)).toContain("index.html");
  expect(marked("dist")).toEqual([]);
});

test("nothing made up is in the built app", () => {
  // A movement of the made-up athlete, the database of the development server, and an id of the made-up rows.
  const marks = ["Tirage au sangle", "/dev-database", "made-"];
  const marked = (directory: string) =>
    marks.filter((mark) => files(directory).some(({ text }) => text.includes(mark)));

  expect(marked("tests")).toEqual(marks);
  expect(files("dist").some(({ text }) => text.includes("CapacitorSQLite"))).toBe(true);
  expect(marked("dist")).toEqual([]);
});
