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
