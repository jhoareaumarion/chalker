import { expect, it } from "vitest";
import run from "../../src/texts/run.fr.json";
import sessionErrors from "../../src/texts/sessionErrors.fr.json";
import { compare, inputs } from "../comparison/compare";

interface Input {
  file: string;
  keys: string[];
}

const files: Record<string, Record<string, string>> = { run, sessionErrors };

/** The texts that the site does not have: the target of ADR 0075, the maxes of ADR 0071. */
const added = [
  "Run.Target",
  "Run.Wod.Max.cal",
  "Run.Wod.Max.m",
  "Run.Max",
  "Run.Max.Line",
  "Run.Max.Done",
  "Run.Max.Hint",
];

compare("run-texts", ({ file, keys }: Input) => keys.map((key) => files[file]?.[key]));

it("every text of a run is compared", () => {
  const compared = [...(inputs("run-texts") as ReadonlyMap<string, Input>).values()];
  expect(compared.map(({ file, keys }) => [file, keys])).toEqual(
    Object.entries(files).map(([file, texts]) => [file, Object.keys(texts).filter((key) => !added.includes(key))]),
  );
});
