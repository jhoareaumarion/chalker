import { expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import type { PartMovement, Session } from "../../src/rules/session";
import {
  runStandardOf,
  SESSION_ADJUSTMENT_DURATION_STEP_SECONDS,
  SESSION_ADJUSTMENT_LOAD_STEP_KG,
  SESSION_ADJUSTMENT_RECOVERY_MINUTES,
  SESSION_ADJUSTMENT_SHARE,
  sessionAdjustmentFewer,
  sessionAdjustmentLighten,
  sessionAdjustmentMinutes,
  sessionAdjustmentPlates,
  sessionAdjustmentRecover,
  sessionAdjustmentStandard,
} from "../../src/rules/session-adjustment";
import { STANDARDS_DUMBBELL_KG, STANDARDS_KETTLEBELL_KG } from "../../src/rules/standards";
import { compare } from "../comparison/compare";
import {
  accessory,
  amrap,
  emom,
  forTime,
  line,
  movement,
  movementCatalogue,
  movements,
  newId,
  quantity,
  session,
  sessions,
  set,
  strength,
} from "../comparison/made-up";

type Input =
  | { rule: "constants" }
  | { rule: "loads"; loads: Decimal[] }
  | { rule: "counts" }
  | { rule: "readyMade"; session: string }
  | { rule: "lighten"; session: Session; wodOnly: boolean }
  | { rule: "recover"; session: Session; description: string };

const standardOf = (set: PartMovement) => runStandardOf(set, movements, movementCatalogue);

function lighten(plan: Session, wodOnly: boolean) {
  const { session: lightened, changes } = sessionAdjustmentLighten(plan, wodOnly, standardOf);
  expect(changes.every((c) => lightened.parts.includes(c.part))).toBe(true);
  return { session: lightened, changes: changes.map((c) => ({ ...c, part: c.part.position })) };
}

const upTo = (most: number) => Array.from({ length: most + 1 }, (_, i) => i);

compare("session-adjustments", (input: Input) => {
  switch (input.rule) {
    case "constants":
      return {
        share: SESSION_ADJUSTMENT_SHARE,
        minutes: SESSION_ADJUSTMENT_RECOVERY_MINUTES,
        step: SESSION_ADJUSTMENT_LOAD_STEP_KG,
        seconds: SESSION_ADJUSTMENT_DURATION_STEP_SECONDS,
      };
    case "loads":
      return input.loads.map((kg) => [
        sessionAdjustmentPlates(kg),
        sessionAdjustmentStandard(kg, STANDARDS_DUMBBELL_KG),
        sessionAdjustmentStandard(kg, STANDARDS_KETTLEBELL_KG),
      ]);
    case "counts":
      return {
        fewer: upTo(60).map(sessionAdjustmentFewer),
        large: sessionAdjustmentFewer(999),
        minutes: upTo(1300)
          .filter((s) => [0, 1, 9].includes(s % 10))
          .map(sessionAdjustmentMinutes),
        longest: sessionAdjustmentMinutes(20000),
      };
    case "readyMade": {
      const plan = sessions.get(input.session);
      if (!plan) throw new Error(`${input.session} is not ready-made`);
      const { session: lightened, changes } = lighten(plan, false);
      return { parts: lightened.parts, changes };
    }
    case "lighten":
      return lighten(input.session, input.wodOnly);
    case "recover":
      return sessionAdjustmentRecover(input.session, input.description, newId);
  }
});

// SessionAdjustmentTests.cs. Its last two tests on the run of an adjusted plan need SessionRun.

const force = () => strength([set("Back squat", 5, 60, { isWarmup: true }), set("Back squat", 3, 100)]);

const renfo = () =>
  accessory([line("KB Row", [10], [quantity("kg", 24)]), line("Bicep curl", [12], [quantity("kg", 20, true)])]);

const wod = (times: number) =>
  forTime(900, [line("Wall ball", [10], [quantity("kg", 9)]), line("Burpee", [10])], { times });

it("lightening takes 25 % off the loads and the volume of the WODs", () => {
  const plan = session("2026-12-25", [force(), renfo(), wod(5)]);
  const { session: lightened, changes } = sessionAdjustmentLighten(plan, false, standardOf);

  const [first, second, third] = lightened.parts;
  expect(first?.type === "strength" && first.sets.map((s) => s.loadKg)).toEqual([Decimal.of(45), Decimal.of(75)]);
  expect(second?.movements.map((l) => l.quantities[0]?.value)).toEqual([Decimal.of(20), Decimal.of("17.5")]);
  expect(third).toMatchObject({ times: 3, timeCapSeconds: 660 });
  expect(third?.movements).toEqual(plan.parts[2]?.movements);
  expect(changes).toContainEqual({
    part: first,
    movementId: movement("Back squat").id,
    what: "load",
    from: Decimal.of(100),
    to: Decimal.of(75),
  });
});

it("a short night alone lightens the WODs only, and the plan received is not changed", () => {
  const plan = session("2026-12-25", [
    force(),
    renfo(),
    wod(1),
    amrap(840, [line("Burpee", [10])]),
    emom(60, 10, [line("Burpee", [5])]),
  ]);
  const before = structuredClone(plan.parts.map((p) => p.type));
  const { session: lightened, changes } = sessionAdjustmentLighten(plan, true, standardOf);

  expect(lightened.parts.slice(0, 2)).toEqual(plan.parts.slice(0, 2));
  expect(changes.map((c) => [c.part.type, c.what])).toEqual([
    ["for_time", "reps"],
    ["for_time", "reps"],
    ["for_time", "duration"],
    ["amrap", "duration"],
    ["emom", "intervals"],
  ]);
  expect(lightened.parts[3]).toMatchObject({ durationSeconds: 600 });
  expect(lightened.parts[4]).toMatchObject({ intervalCount: 7 });
  expect(plan.parts.map((p) => p.type)).toEqual(before);
  expect(plan.parts[3]).toMatchObject({ durationSeconds: 840 });
});

it("an active recovery replaces the parts, and the plan keeps its last change", () => {
  const plan = session("2026-12-25", [force(), wod(1)]);
  const recovered = sessionAdjustmentRecover(plan, "Récup active · 20 min", newId);
  expect(recovered.parts).toMatchObject([{ type: "free_form", description: "Récup active · 20 min", position: 0 }]);
  expect(recovered.updatedAt).toBe(plan.updatedAt);
});

it("a movement an athlete added has no standard bells, even with the name of one of the seed", () => {
  const row = movement("KB Row");
  const added = new Map([[row.id, { ...row, createdByAthleteId: "someone" }]]);
  const sets = line("KB Row", [10], [quantity("kg", 24)]);
  expect(sets.map((s) => runStandardOf(s, movements, movementCatalogue))).toEqual(["kettlebell"]);
  expect(sets.map((s) => runStandardOf(s, added, movementCatalogue))).toEqual([null]);
});
