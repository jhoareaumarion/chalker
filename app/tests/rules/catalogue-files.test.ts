import { benchmarkCatalogueParse } from "../../src/rules/benchmark-catalogue-rules";
import { movementCatalogueParse } from "../../src/rules/movement-catalogue-rules";
import { placeCatalogueParse } from "../../src/rules/place-catalogue-rules";
import { InvalidCatalogueError } from "../../src/rules/seed-file";
import { skillCatalogueParse } from "../../src/rules/skill-catalogue-rules";
import { compare } from "../comparison/compare";
import { movementCatalogue } from "../comparison/made-up";

interface Input {
  catalogue: "movement" | "skill" | "benchmark" | "place";
  json: string;
  movements: boolean;
}

function parse({ catalogue, json, movements }: Input) {
  if (catalogue === "movement") return movementCatalogueParse(json).all;
  if (catalogue === "skill") return skillCatalogueParse(json, movements ? movementCatalogue : null).skillsets;
  if (catalogue === "benchmark") return benchmarkCatalogueParse(json, movementCatalogue).all;
  return placeCatalogueParse(json).all;
}

compare("catalogue-files", (input: Input) => {
  try {
    return { errors: null, entries: parse(input) };
  } catch (problem) {
    if (!(problem instanceof InvalidCatalogueError)) throw problem;
    // What the C# says of a file it cannot read is System.Text.Json's own.
    const errors = problem.errors.map((e) => (e.startsWith("The file is not valid: ") ? "The file is not valid" : e));
    return { errors, entries: null };
  }
});
