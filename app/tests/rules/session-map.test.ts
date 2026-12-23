import type { Decimal } from "../../src/rules/decimal";
import type { Movement } from "../../src/rules/movement";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { SessionPart } from "../../src/rules/session";
import {
  type SessionMap,
  sessionMapLevelsOf,
  sessionMapOf,
  sessionMapScores,
  sessionMapWork,
} from "../../src/rules/session-map";
import { compare } from "../comparison/compare";
import { movementCatalogue, movements } from "../comparison/made-up";

interface Input {
  parts: SessionPart[];
  performedOn: string;
  records: RepMaxRecord[];
  withWarmups: boolean;
  /** Movements that take the place of the made-up ones with the same id. */
  added: Movement[];
  /** By lift, what `MovementCatalogue.RatiosFor` gives. */
  ratios: Record<string, Record<string, Decimal>>;
  muscles: string[];
}

compare("session-map", ({ parts, performedOn, records, withWarmups, added, ratios, muscles }: Input) => {
  const map: SessionMap = {
    catalogue: movementCatalogue,
    movements: new Map([...movements, ...added.map((m) => [m.id, m] as const)]),
    records,
    withWarmups,
    ratiosFor: (lift) => ratios[lift.id] ?? {},
  };
  const used = new Set(
    parts.flatMap((p) => [...p.movements, ...(p.type === "strength" ? p.sets : [])].map((s) => s.movementId)),
  );
  return {
    levels: sessionMapOf(map, parts, performedOn, muscles),
    scores: sessionMapScores(map, parts, performedOn),
    work: sessionMapWork(map, parts, performedOn),
    movements: [...used].map((id) => ({ id, levels: sessionMapLevelsOf(map, id) })),
  };
});
