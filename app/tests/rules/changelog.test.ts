import { expect, it } from "vitest";
import { type ChangelogEntry, type ChangelogMinor, changelogGroup, changelogOf } from "../../src/rules/changelog";
import { compare } from "../comparison/compare";

interface Input {
  entries: ChangelogEntry[];
  minors: ChangelogMinor[];
}

compare("changelog", ({ entries, minors }: Input) => changelogGroup(entries, minors));

it("sorts the file before grouping it, as the site does when it reads it", () => {
  const entry = (version: string) => ({ version, date: "2026-12-20", area: "Accueil", text: version });
  const view = changelogOf([entry("0.129.2"), entry("0.129.10")], []);
  expect(view.since?.pages[0]?.items.map((item) => item.version)).toStrictEqual(["0.129.10", "0.129.2"]);
});
