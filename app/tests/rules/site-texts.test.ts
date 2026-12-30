import { expect, it } from "vitest";
import benchmarks from "../../src/texts/benchmarks.fr.json";
import muscles from "../../src/texts/muscles.fr.json";
import partText from "../../src/texts/partText.fr.json";
import sessions from "../../src/texts/sessions.fr.json";
import skillPages from "../../src/texts/skillPages.fr.json";
import skillsets from "../../src/texts/skillsets.fr.json";
import trends from "../../src/texts/trends.fr.json";
import { compare, inputs } from "../comparison/compare";

interface Input {
  file: string;
  keys: string[];
}

const files: Record<string, Record<string, string>> = {
  partText,
  skillsets,
  muscles,
  skillPages,
  sessions,
  benchmarks,
  trends,
};

/** The texts that the site does not have: the maxes of ADR 0071, and the loads and rests of ADR 0078. */
const added = [
  ...["Max.cal", "Max.m", "Max.cal.Line", "Max.m.Line", "MaxReps.Done"],
  ...["Tag.Estimated", "Tag.SetRest", "Set.Group.Max", "Set.Group.Unknown"],
];

compare("site-texts", ({ file, keys }: Input) => keys.map((key) => files[file]?.[key]));

it("every text of the app that comes from the site is compared", () => {
  const compared = [...(inputs("site-texts") as ReadonlyMap<string, Input>).values()];
  expect(compared.map(({ file, keys }) => [file, keys])).toEqual(
    Object.entries(files).map(([file, texts]) => [file, Object.keys(texts).filter((key) => !added.includes(key))]),
  );
});
