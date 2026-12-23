import {
  BENCHMARK_CATALOGUE_LEVELS,
  benchmarkCatalogueCode,
  benchmarkCatalogueLevelFromCode,
} from "../../src/rules/benchmark-catalogue-rules";
import { LIFT_INTERFERENCE_EXPLICIT_REASONS } from "../../src/rules/lift-interference";
import type { Movement } from "../../src/rules/movement";
import * as movements from "../../src/rules/movement-catalogue-rules";
import {
  MOVEMENT_NAME_MAX_LENGTH,
  MOVEMENT_NAME_MIN_LENGTH,
  movementIsValidName,
} from "../../src/rules/movement-rules";
import { placeCatalogueFindArea } from "../../src/rules/place-catalogue-rules";
import { SKILL_ACHIEVEMENT_KEY_MAX_LENGTH } from "../../src/rules/skill-achievement";
import type { Skill } from "../../src/rules/skill-catalogue";
import { skillCatalogueFind, skillCatalogueLevel } from "../../src/rules/skill-catalogue-rules";
import { compare } from "../comparison/compare";
import { movementCatalogue, placeCatalogue, skillCatalogue } from "../comparison/made-up";

type Input =
  | { ask: "constants" }
  | { ask: "codes"; codes: (string | null)[] }
  | { ask: "names"; names: (string | null)[] }
  | { ask: "ladders" | "skills"; keys: string[] }
  | { ask: "movements"; names: string[] }
  | { ask: "ratios"; lift: Movement; lifts: Movement[] }
  | { ask: "level"; sets: string[][] }
  | { ask: "areas"; keys: (string | null)[] };

compare("catalogue-searches", (input: Input) => {
  switch (input.ask) {
    case "constants":
      return {
        families: movements.MOVEMENT_CATALOGUE_FAMILIES,
        implementNames: movements.MOVEMENT_CATALOGUE_IMPLEMENT_NAMES,
        patterns: movements.MOVEMENT_CATALOGUE_PATTERNS,
        groups: movements.MOVEMENT_CATALOGUE_GROUPS,
        muscles: movements.MOVEMENT_CATALOGUE_MUSCLES,
        nameMinLength: MOVEMENT_NAME_MIN_LENGTH,
        nameMaxLength: MOVEMENT_NAME_MAX_LENGTH,
        explicitReasons: LIFT_INTERFERENCE_EXPLICIT_REASONS,
        keyMaxLength: SKILL_ACHIEVEMENT_KEY_MAX_LENGTH,
        levels: BENCHMARK_CATALOGUE_LEVELS,
      };
    case "codes":
      return {
        found: input.codes.map(benchmarkCatalogueLevelFromCode),
        codes: BENCHMARK_CATALOGUE_LEVELS.map(({ level }) => benchmarkCatalogueCode(level)),
      };
    case "names":
      return input.names.map(movementIsValidName);
    case "ladders":
      return input.keys.map(
        (key) => movements.movementCatalogueLadderOf(movementCatalogue, key)?.map((m) => m.name) ?? null,
      );
    case "movements":
      return input.names.map((name) => {
        const skill = { name } as Skill;
        return movements.movementCatalogueOfSkill(movementCatalogue, skill)?.name ?? null;
      });
    case "ratios":
      return Object.entries(movements.movementCatalogueRatiosFor(movementCatalogue, input.lift, input.lifts)).map(
        ([id, ratio]) => ({ id, ratio }),
      );
    case "skills":
      return input.keys.map((key) => skillCatalogueFind(skillCatalogue, key)?.name ?? null);
    case "level":
      return input.sets.map((set) => skillCatalogueLevel(skillCatalogue, new Set(set)).map((s) => s.key));
    case "areas":
      return input.keys.map((key) => placeCatalogueFindArea(placeCatalogue, key));
  }
});
