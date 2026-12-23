import type { Movement } from "../../src/rules/movement";
import type { Session } from "../../src/rules/session";
import { sessionEquipmentFor, sessionEquipmentOf, sessionEquipmentUsesBar } from "../../src/rules/session-equipment";
import type { RunStep } from "../../src/rules/session-run";
import { compare } from "../comparison/compare";
import { movementCatalogue, movements } from "../comparison/made-up";

interface Input {
  session: Session;
  own: Movement[];
  steps: Pick<RunStep, "line" | "force">[];
  implementNames: string[];
}

compare("session-equipments", ({ session, own, steps, implementNames }: Input) => {
  const known = new Map([...movements, ...own.map((m) => [m.id, m] as const)]);
  return {
    all: sessionEquipmentFor(session, known, movementCatalogue, implementNames),
    parts: session.parts.map((p) => sessionEquipmentOf(p, known, movementCatalogue, implementNames)),
    bar: steps.map((step) => sessionEquipmentUsesBar(step, known, movementCatalogue)),
  };
});
