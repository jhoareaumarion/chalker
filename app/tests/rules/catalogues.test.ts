import { expect } from "vitest";
import {
  type Benchmark,
  benchmarkCatalogueFind,
  benchmarkFits,
  benchmarkLoadFor,
  benchmarkVersion,
} from "../../src/rules/benchmark-catalogue";
import { type Movement, movementIsSeeded, movementKeyOf } from "../../src/rules/movement";
import {
  movementCatalogueFind,
  type SeedMovement,
  seedMovementDefaultUnit,
  seedMovementGesture,
} from "../../src/rules/movement-catalogue";
import type { TrainingPlace } from "../../src/rules/place-catalogue";
import { QUANTITY_UNITS } from "../../src/rules/quantity";
import { renfoPlannerIsHeldInEachHand, renfoPlannerIsLoadedHold } from "../../src/rules/renfo-planner";
import { type Skill, skillCatalogueLeadsTo, skillFull } from "../../src/rules/skill-catalogue";
import { standardsFor } from "../../src/rules/standards";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movementCatalogue, sessions, skillCatalogue } from "../comparison/made-up";

type Input =
  | { movement: Movement; seed: SeedMovement | null }
  | { skill: Skill }
  | { benchmark: Benchmark }
  | { place: TrainingPlace }
  | { unknown: (string | null)[] };

compare("catalogues", (input: Input) => {
  if ("movement" in input) {
    const { movement, seed } = input;
    expect(movementCatalogueFind(movementCatalogue, movement.nameKey)).toEqual(seed);
    return {
      key: movementKeyOf(movement.name),
      isSeeded: movementIsSeeded(movement),
      gesture: seed && seedMovementGesture(seed),
      defaultUnit: seed && seedMovementDefaultUnit(seed),
      isLoadedHold: renfoPlannerIsLoadedHold(movement.name),
      isHeldInEachHand: renfoPlannerIsHeldInEachHand(movement.name),
      standards: QUANTITY_UNITS.map((u) => standardsFor(seed?.implements ?? null, u.unit)),
    };
  }
  if ("skill" in input) {
    return {
      full: skillFull(input.skill),
      leadsTo: skillCatalogueLeadsTo(skillCatalogue, input.skill.key).map((s) => s.key),
    };
  }
  if ("benchmark" in input) {
    const { benchmark } = input;
    return {
      found: benchmarkCatalogueFind(benchmarkCatalogue, benchmark.key)?.name,
      loads: (["rx", "scaled", "beginner"] as const).map((level) =>
        benchmarkVersion(benchmark, level).lines.map(({ load }) => ({
          women: load && benchmarkLoadFor(load, "women"),
          men: load && benchmarkLoadFor(load, "men"),
        })),
      ),
      fits: [...sessions].map(([session, { parts }]) => ({
        session,
        parts: parts.map((part) => benchmarkFits(benchmark, part)),
      })),
    };
  }
  if ("place" in input) return { name: input.place.name };
  return input.unknown.map((key) => benchmarkCatalogueFind(benchmarkCatalogue, key));
});
