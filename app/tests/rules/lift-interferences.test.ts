import { liftInterferenceBetween } from "../../src/rules/lift-interference";
import { movementKeyOf } from "../../src/rules/movement";
import { movementCatalogueFind, type SeedMovement } from "../../src/rules/movement-catalogue";
import { compare } from "../comparison/compare";
import { movementCatalogue } from "../comparison/made-up";

type Input = { lift: string } | { a: SeedMovement; others: SeedMovement[] } | { a: SeedMovement; b: SeedMovement };

const lifts = movementCatalogue.all.filter((m) => m.isLift);

compare("lift-interferences", (input: Input) => {
  if ("lift" in input) {
    const lift = movementCatalogueFind(movementCatalogue, movementKeyOf(input.lift));
    return lift && lifts.map((other) => liftInterferenceBetween(lift, other));
  }
  if ("others" in input) return input.others.map((b) => liftInterferenceBetween(input.a, b));
  return { forward: liftInterferenceBetween(input.a, input.b), backward: liftInterferenceBetween(input.b, input.a) };
});
