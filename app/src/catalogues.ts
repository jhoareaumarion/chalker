import benchmarks from "../../seed/benchmarks.json?raw";
import boardNameRules from "../../seed/board-name-rules.json?raw";
import movementAliases from "../../seed/movement-aliases.json?raw";
import movements from "../../seed/movements.json?raw";
import places from "../../seed/places.json?raw";
import skills from "../../seed/skills.json?raw";
import { readSeedCatalogues } from "./rules/seed-catalogues";

// The catalogues of seed/, inside the app: the build puts the files in, and fails when one is wrong (vite.config.ts).

export const catalogues = readSeedCatalogues({
  movements,
  "movement-aliases": movementAliases,
  skills,
  benchmarks,
  places,
  "board-name-rules": boardNameRules,
});
