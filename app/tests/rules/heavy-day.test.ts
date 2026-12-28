import { describe, expect, it } from "vitest";
import { addDays } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { isHeavyDay, risesHeld, risesOf } from "../../src/rules/heavy-day";
import type { PlannedSet, Session } from "../../src/rules/session";
import { planTexts } from "../../src/texts/texts";
import {
  accessory,
  line,
  movement,
  movementCatalogue,
  movements,
  newId,
  quantity,
  session,
} from "../comparison/made-up";

// A day of great fatigue holds the rise of a proposed Renfo (#1372, ADR 0075 section 6).

const BASE = "Base · 12 à 15 reps, en gardant 1 à 3 reps en réserve.";
const STRENGTH = "Force · 3 à 6 reps, en gardant 1 à 3 reps en réserve.";

type Set = readonly [reps: number, kg?: number | string | undefined];
const lineOf = (name: string, [reps, kg]: Set) => line(name, [reps], kg === undefined ? [] : [quantity("kg", kg)]);

/** Two sets of a movement done as they were planned, unless `done` says otherwise. */
function did(
  name: string,
  planned: Set,
  done: readonly number[] = [planned[0], planned[0]],
  more: Partial<Session> = {},
) {
  const [reps, kg] = planned;
  return session(
    "2026-12-20",
    done.map((count) => accessory([lineOf(name, [count, kg])])),
    {
      plannedSets: [0, 1].map(
        (position): PlannedSet => ({
          id: newId(),
          position,
          movementId: movement(name).id,
          reps,
          loadKg: kg === undefined ? null : Decimal.of(kg),
          pair: false,
          seconds: null,
          heldSeconds: null,
          isWarmup: false,
        }),
      ),
      ...more,
    },
  );
}

const planned = (name: string, set: Set, description: string | null = BASE) =>
  session("2026-12-24", [accessory([lineOf(name, set)], { times: 2, description })], { isPlanned: true });

const rises = (plan: Session, ...history: Session[]) =>
  risesOf(plan, { catalogue: movementCatalogue, movements, history, heavyDays: new Set(), text: planTexts });

/** « 13 × 60 », what is planned once held. */
function held(name: string, set: Set, history: readonly Session[], description: string | null = BASE): string | null {
  const plan = planned(name, set, description);
  const found = rises(plan, ...history);
  if (found.length === 0) return null;
  const [one] = risesHeld(plan, found).parts[0]?.movements ?? [];
  const kg = one?.quantities[0]?.value;
  return `${one?.reps}${kg ? ` × ${kg}` : ""}`;
}

it("is a fatigue of 7 or a soreness of 4, and nothing without an answer", () => {
  const heavy = (fatigue: number | null, soreness: number | null) => isHeavyDay({ fatigue, soreness });
  expect([heavy(7, null), heavy(null, 4), heavy(10, 0), heavy(0, 6)]).toEqual([true, true, true, true]);
  expect([heavy(6, 3), heavy(null, null), isHeavyDay(null)]).toEqual([false, false, false]);
});

describe("on a heavy day, a movement planned above the last time", () => {
  it("goes back to its reps", () => {
    expect(held("Bench press", [13, 60], [did("Bench press", [12, 60])])).toBe("12 × 60");
    expect(held("Back squat", [4, 85], [did("Back squat", [3, 85])], STRENGTH)).toBe("3 × 85");
    expect(held("Ring row", [9], [did("Ring row", [8])])).toBe("8");
  });

  it("goes back to its load, with the reps of that time", () => {
    expect(held("Bench press", [12, "62.5"], [did("Bench press", [15, 60])])).toBe("15 × 60");
    // Twelve were planned and fifteen done.
    expect(held("Bench press", [12, "62.5"], [did("Bench press", [12, 60], [15, 16])])).toBe("15 × 60");
  });

  it("is only one that was going up", () => {
    expect(held("Bench press", [12, 60], [did("Bench press", [12, 60])])).toBeNull();
    expect(held("Bench press", [13, "57.5"], [did("Bench press", [13, 60], [10, 10])])).toBeNull();
    // The same again after reps that were short.
    expect(held("Bench press", [14, 60], [did("Bench press", [14, 60], [14, 12])])).toBeNull();
    expect(held("Bench press", [12, 60], [])).toBeNull();
  });

  it("is of a proposed Renfo, not typed by the athlete, nor a power movement", () => {
    const history = [did("Bench press", [12, 60])];
    expect(held("Bench press", [13, 60], history, null)).toBeNull();
    expect(held("Bench press", [13, 60], history, "Lentement")).toBeNull();
    expect(held("Hang power clean", [3, 65], [did("Hang power clean", [3, 60])])).toBeNull();
  });

  it("does not go back to the other prescription, nor to a session lightened by the nights", () => {
    expect(held("Bench press", [3, 85], [did("Bench press", [15, 60])], STRENGTH)).toBeNull();
    const lightened = did("Bench press", [12, 45], undefined, { adjustment: "lighten" });
    expect(held("Bench press", [13, 60], [lightened, did("Bench press", [12, 60])])).toBe("12 × 60");
  });
});

it("the other lines, and a plan without a rise, do not change", () => {
  const plan = session(
    "2026-12-24",
    [accessory([lineOf("Bench press", [13, 60]), lineOf("Bicep curl", [12, 10])], { description: BASE })],
    { isPlanned: true },
  );
  const found = rises(plan, did("Bench press", [12, 60]), {
    ...did("Bicep curl", [12, 10]),
    performedOn: addDays("2026-12-20", -1),
  });
  expect(found).toHaveLength(1);
  const [part] = risesHeld(plan, found).parts;
  expect(part?.movements[1]).toBe(plan.parts[0]?.movements[1]);
  expect(risesHeld(plan, [])).toBe(plan);
});

it("a loaded hold goes back to its load", () => {
  const name = "Farmer carry";
  const hold = (kg: number) => line(name, [null], [quantity("kg", kg)]);
  const last = session("2026-12-20", [accessory([hold(24)])], {
    plannedSets: [
      {
        id: newId(),
        position: 0,
        movementId: movement(name).id,
        reps: null,
        loadKg: Decimal.of(24),
        pair: false,
        seconds: 30,
        heldSeconds: 45,
        isWarmup: false,
      },
    ],
  });
  const plan = session("2026-12-24", [accessory([hold(32)], { description: "Base · Tenues : 30 à 45 s." })], {
    isPlanned: true,
  });
  expect(rises(plan, last)).toMatchObject([{ reps: null, load: { from: Decimal.of(32), to: Decimal.of(24) } }]);
});
