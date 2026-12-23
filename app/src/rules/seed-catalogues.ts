import type { BenchmarkCatalogue } from "./benchmark-catalogue";
import { benchmarkCatalogueParse } from "./benchmark-catalogue-rules";
import { type BoardNameRules, boardNameRulesParse } from "./board-name-rules";
import { type MovementAliases, movementAliasesParse } from "./movement-aliases";
import type { MovementCatalogue } from "./movement-catalogue";
import { movementCatalogueParse } from "./movement-catalogue-rules";
import type { PlaceCatalogue } from "./place-catalogue";
import { placeCatalogueParse } from "./place-catalogue-rules";
import type { SkillCatalogue } from "./skill-catalogue";
import { skillCatalogueParse } from "./skill-catalogue-rules";

// The files of seed/, read together: each is checked against the movements it names.

/** The text of each file of seed/, by its name without ".json". */
export interface SeedTexts {
  readonly movements: string;
  readonly "movement-aliases": string;
  readonly skills: string;
  readonly benchmarks: string;
  readonly places: string;
  readonly "board-name-rules": string;
}

export interface SeedCatalogues {
  readonly movements: MovementCatalogue;
  readonly aliases: MovementAliases;
  readonly skills: SkillCatalogue;
  readonly benchmarks: BenchmarkCatalogue;
  readonly places: PlaceCatalogue;
  readonly boardNameRules: BoardNameRules;
}

/** Throws `InvalidCatalogueError` for the first file that is wrong, listing all its problems. */
export function readSeedCatalogues(texts: SeedTexts): SeedCatalogues {
  const movements = movementCatalogueParse(texts.movements);
  return {
    movements,
    aliases: movementAliasesParse(texts["movement-aliases"], new Set(movements.all.map((m) => m.name))),
    skills: skillCatalogueParse(texts.skills, movements),
    benchmarks: benchmarkCatalogueParse(texts.benchmarks, movements),
    places: placeCatalogueParse(texts.places),
    boardNameRules: boardNameRulesParse(texts["board-name-rules"]),
  };
}
