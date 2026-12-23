import type { BodyWeight } from "../../src/rules/body-weight";
import { weightsNewestFirst, weightsTyped } from "../../src/rules/weights";
import { compare } from "../comparison/compare";

compare("weight-lists", ({ weights }: { weights: BodyWeight[] }) => ({
  newestFirst: weightsNewestFirst(weights).map((w) => w.id),
  typed: weightsTyped(weights).map((w) => w.id),
}));
