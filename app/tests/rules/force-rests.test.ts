import { forceRestsOf } from "../../src/rules/force-rests";
import { movementKeyOf } from "../../src/rules/movement";
import { movementCatalogueFind } from "../../src/rules/movement-catalogue";
import { prAttemptsIsAttempt } from "../../src/rules/pr-attempts-rules";
import type { StrengthPart } from "../../src/rules/session";
import { compare } from "../comparison/compare";
import { movementCatalogue } from "../comparison/made-up";

compare("force-rests", ({ lift, part }: { lift: string; part: StrengthPart }) => {
  const seed = movementCatalogueFind(movementCatalogue, movementKeyOf(lift));
  return (
    seed && {
      isAttempt: prAttemptsIsAttempt(part),
      rests: forceRestsOf(part, seed, false),
      proposed: forceRestsOf(part, seed, true),
    }
  );
});
