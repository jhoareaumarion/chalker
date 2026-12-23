import { expect, it } from "vitest";
import { catalogues } from "../src/catalogues";
import { benchmarkCatalogue, movementCatalogue, placeCatalogue, skillCatalogue } from "./comparison/made-up";

// The catalogues the app ships are those the C# reads from seed/, entry for entry and in the same order.

it("the movements of the app are those of the site", () => {
  expect(catalogues.movements.all).toStrictEqual(movementCatalogue.all);
});

it("the skills of the app are those of the site", () => {
  expect(catalogues.skills.skillsets).toStrictEqual(skillCatalogue.skillsets);
});

it("the benchmarks of the app are those of the site", () => {
  expect(catalogues.benchmarks.all).toStrictEqual(benchmarkCatalogue.all);
});

it("the places of the app are those of the site", () => {
  expect(catalogues.places.all).toStrictEqual(placeCatalogue.all);
});
