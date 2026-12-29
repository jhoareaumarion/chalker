import { describe, expect, it } from "vitest";
import { type Athlete, newAthlete } from "../../src/rules/athlete";
import { Decimal } from "../../src/rules/decimal";
import type { Movement } from "../../src/rules/movement";
import { movementCatalogueFind } from "../../src/rules/movement-catalogue";
import { type MovementChoice, movementChoicesFind, newMovementChoices } from "../../src/rules/movement-choices";
import { trainingAreaAllows } from "../../src/rules/place-catalogue";
import { placeCatalogueFindArea } from "../../src/rules/place-catalogue-rules";
import { type Draw, type DrawnPart, planCanDraw, planDraw, planMove, planReplaced } from "../../src/rules/plan-draw";
import { PLAN_HISTORY_SESSIONS, planBarbellKg, planHistory } from "../../src/rules/plan-loads";
import {
  type Plan,
  type PlanSetup,
  planForLifts,
  planForSkills,
  planLiftChanged,
  planLiftsAdvice,
  planPropose,
} from "../../src/rules/plan-proposal";
import { prPlanOf, prPlanParts, prPlanProposal } from "../../src/rules/pr-plan";
import { PRESCRIPTION_BASE } from "../../src/rules/renfo-planner";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { PlannedSet, Session, StrengthSet } from "../../src/rules/session";
import { newPartForm, type PartForm } from "../../src/rules/session-form";
import { skillCatalogueGet, skillFull } from "../../src/rules/skill-catalogue";
import { newSkillProgress } from "../../src/rules/skill-progress";
import {
  SKILL_RENFO_DEFAULT_AREA,
  skillRenfoChoose,
  skillRenfoSkills,
  skillRenfoSkillsets,
} from "../../src/rules/skill-renfo";
import { planTexts } from "../../src/texts/texts";
import {
  accessory,
  benchmarkCatalogue,
  line,
  movement,
  movementCatalogue,
  movements,
  placeCatalogue,
  quantity,
  record,
  session,
  set,
  skillCatalogue,
  strength,
} from "../comparison/made-up";

// PlanRenfoTests.cs and LiftRenfoTests.cs: the site puts a proposal together, and changes a line of it, as it reads the
// database, so what they give is written here and not in a comparison.

const today = "2026-12-14";

interface More {
  records?: readonly RepMaxRecord[];
  levels?: Readonly<Record<string, number>>;
  history?: readonly Session[];
  athlete?: Partial<Athlete>;
  area?: string;
  asked?: Readonly<Record<string, string>>;
  warmupEnabled?: boolean;
  added?: Movement;
}

function setup({ records = [], levels = {}, history = [], athlete, warmupEnabled = true, added }: More): PlanSetup {
  const all = new Map(added ? [...movements, [added.id, added]] : movements);
  return {
    data: { catalogue: movementCatalogue, movements: all, records, history, today },
    choices: newMovementChoices(all.values(), movementCatalogue),
    tree: skillCatalogue,
    progress: newSkillProgress(skillCatalogue, levels),
    athlete: { ...newAthlete(), ...athlete },
    warmupEnabled,
    text: planTexts,
  };
}

const areaOf = (key: string | undefined) => placeCatalogueFindArea(placeCatalogue, key ?? null);

const forSkills = (keys: readonly string[], more: More = {}) =>
  planForSkills(setup(more), keys, more.asked ?? {}, areaOf(more.area));

const forLifts = (names: readonly string[], more: More = {}) =>
  planForLifts(
    setup(more),
    names.map((name) => movement(name).id),
    areaOf(more.area),
  );

function made(plan: Plan | null): Plan {
  if (!plan) throw new Error("The choice is refused");
  return plan;
}

const done = (...keys: string[]) =>
  Object.fromEntries(keys.map((key) => [key, skillFull(skillCatalogueGet(skillCatalogue, key))]));

const nameOf = (id: string | null | undefined) => (id ? movements.get(id)?.name : undefined);

/** A part in a line: its sets, its movements with their reps, load and rest, and what it says. */
function shown(part: PartForm | undefined): string {
  if (!part) return "";
  if (part.type === "strength") {
    const sets = part.sets.map((s) => `${s.warmup ? "w" : ""}${s.reps}x${s.load}`).join(" ");
    return `${nameOf(part.lifts[0])}, ${part.forceCapMin} min: ${sets}`;
  }
  const lines = part.movements.map((id, line) => {
    const { value, unit, pair } = part.qty.find((q) => q.line === line) ?? { value: null, unit: null, pair: false };
    const load = value ? ` ${value} ${unit}${pair ? " x 2" : ""}` : "";
    return `${nameOf(id)}${part.reps[line] ? ` ${part.reps[line]}` : ""}${load}`;
  });
  return `${part.times ?? 1} x ${lines.join(", ")}: ${part.description}`;
}

const propose = (plan: Plan | null) => planPropose(made(plan)).parts.map(shown);

const bench = record("Bench press", 1, 100, today);

const BASE = "Base · 12 à 15 reps, en gardant 1 à 3 reps en réserve.";
const FAR = BASE.replace("15", "20");
const STRENGTH = "Force · 3 à 6 reps, en gardant 1 à 3 reps en réserve.";
const POWER = "Puissance · 3 reps rapides, loin de l'échec.";

const asOnTheSite = (plan: Plan): Plan => ({ ...plan, data: { ...plan.data, asSite: true } });

describe("a Renfo for skills", () => {
  it("is in base without a 1RM, in strength with one, and in the type asked for", () => {
    const [, first] = propose(forSkills(["ring-row"]));
    expect(first).toBe(`4 x DB Row 12 12,5 kg, Bicep curl 12 12,5 kg, Rest 1:30: Superset A · ${FAR}`);
    expect(propose(forSkills(["ring-row"], { records: [bench] })).slice(1, 3)).toEqual([
      `5 x Pendlay row 3 72,5 kg, Rest 2:30: ${STRENGTH}`,
      `4 x Bicep curl 12 12,5 kg, Rest 1:30: ${FAR}`,
    ]);
    expect(propose(forSkills(["ring-row"], { records: [bench], asked: { "ring-row": "base" } }))[1]).toMatch(/^4 x /);
    expect(made(forSkills(["ring-row"], { records: [bench], asked: { "ring-row": "power" } })).types).toEqual({
      "ring-row": "strength",
    });
  });

  it("starts with a warm-up, unless the site proposes none", () => {
    const plan = made(forSkills(["ring-row", "knee-push-up"]));
    const { parts, summary } = planPropose(plan);
    expect(parts.map((p) => p.warmup)).toEqual([true, ...parts.slice(1).map(() => false)]);
    expect(summary?.warmupMinutes).toBe(10);
    const without = planPropose({ ...plan, warmupEnabled: false });
    expect(without.parts.map(shown)).toEqual(parts.slice(1).map(shown));
    expect(without.summary).toEqual({ ...summary, minutes: (summary?.minutes ?? 0) - 10, warmupMinutes: 0 });
  });

  it("letters its supersets, and rounds its minutes up", () => {
    const { parts, summary } = planPropose(made(forSkills(["ring-row", "knee-push-up"])));
    expect(parts.slice(1).map((p) => p.description?.split(" · ")[0])).toEqual(["Superset A", "Superset B"]);
    expect(summary).toEqual({ minutes: 38, warmupMinutes: 10, movements: 4 });
  });

  it("puts the power movements first, at a share of the 1RM", () => {
    const records = [record("Hang power clean", 1, 100, today)];
    const parts = propose(forSkills(["double-under"], { records, levels: done("single-under") }));
    expect(parts[1]).toBe(`5 x Hang power clean 3 65 kg, Rest 2:00: ${POWER}`);
    expect(parts[2]).toMatch(/^5 x Push jerk 3/);
    expect(parts[3]).toMatch(/^4 x Standing calf raise 12/);
  });

  it("loads a movement from its reference lift, and a carry in each hand", () => {
    const shrug = propose(forSkills(["half-wall-walk"], { records: [record("Strict press", 1, 100, today)] }));
    expect(shrug.join()).toContain("Overhead shrug 12 57,5 kg");
    const carry = propose(forSkills(["box-knee-raise"], { records: [record("Deadlift", 1, 100, today)] }));
    expect(carry.join()).toContain("Farmer carry 32 kg x 2");
  });

  it("practises a skill that is started", () => {
    const plan = made(forSkills(["push-up"], { levels: { ...done("knee-push-up"), "push-up": 2 } }));
    expect(plan.types).toEqual({ "push-up": "transfer" });
    expect(shown(planPropose(plan).parts[1])).toMatch(
      /^5 x Push-up 1, Rest .*: Transfert · 1 reps par série, la moitié de ton meilleur enchaînement\.$/,
    );
  });

  it("has nothing when the place allows nothing of what the skills need", () => {
    expect(planPropose(made(forSkills(["rope-foot-lock"], { area: "home" })))).toEqual({
      parts: [],
      summary: null,
      whys: new Map(),
    });
    expect(propose(forSkills(["rope-foot-lock"])).length).toBeGreaterThan(1);
  });

  it("refuses a skill that is locked, unknown or without a Renfo", () => {
    for (const keys of [[], ["bar-dip"], ["air-squat"], ["unknown"]]) expect(forSkills(keys)).toBeNull();
  });
});

describe("a Renfo for lifts", () => {
  const records = [record("Back squat", 1, 105, today), record("Deadlift", 1, 130, today)];

  it("has the Force part of each lift in the order chosen, then their supports", () => {
    const { parts, summary } = planPropose(made(forLifts(["Deadlift", "Back squat"], { records })));
    expect(parts.map((p) => p.type)).toEqual(["accessory", "strength", "strength", "accessory"]);
    expect(parts.slice(1, 3).map(shown)).toEqual([
      "Deadlift, 20 min: w5x65 w3x90 3x110 3x110 3x110 3x110",
      "Back squat, 20 min: w5x52,5 w3x72,5 3x90 3x90 3x90 3x90",
    ]);
    expect(summary?.warmupMinutes).toBe(10);
    const unmarked = planPropose(made(forLifts(["Back squat"], { records, warmupEnabled: false }))).parts;
    expect(shown(unmarked[0])).toBe("Back squat, 20 min: 5x52,5 3x72,5 3x90 3x90 3x90 3x90");
    // 56 and a half, rounded up.
    expect(planPropose(made(forLifts(["Clean"], { records }))).summary?.minutes).toBe(57);
  });

  it("starts a lift without a record from an estimate, else from a base", () => {
    const clean = forLifts(["Clean"], { records: [record("Power clean", 1, "67.5", today)] })?.lifts[0];
    expect([clean?.max.kind, clean?.max.from, clean?.attempt.basis]).toEqual(["estimate", "Power clean", "estimate"]);
    const base = forLifts(["Back squat"], { athlete: { sex: "men" } })?.lifts[0];
    expect([base?.max.loadKg.toString(), base?.attempt.basis]).toEqual(["40", "start"]);
  });

  it("refuses more than two lifts, the same twice, one without a Renfo, or one the place cannot hold", () => {
    expect(forLifts(["Back squat"], { area: "mvp-floor" })).not.toBeNull();
    expect(forLifts(["Back squat"], { area: "home" })).toBeNull();
    for (const names of [[], ["Back squat", "Back squat"], ["Back squat", "Deadlift", "Clean"], ["Pull-up"]]) {
      expect(forLifts(names)).toBeNull();
    }
    expect(planForLifts(setup({}), ["unknown"], null)).toBeNull();
    const own = { ...movement("Back squat"), createdByAthleteId: "someone" };
    expect(forLifts(["Back squat"], { added: own })).toBeNull();
  });

  it("follows the sets that the athlete changes, with no target", () => {
    const plan = made(forLifts(["Back squat", "Deadlift"], { records }));
    const changed = (sets: readonly StrengthSet[], of = plan) => {
      const part = strength(sets);
      return planLiftChanged(of, { ...part, sets: part.sets.toReversed() });
    };
    const warm = [set("Back squat", 5, "52.5", { isWarmup: true }), set("Back squat", 3, "72.5", { isWarmup: true })];
    const work = (...loads: (number | string)[]) => loads.map((kg) => set("Back squat", 3, kg));
    const card = changed([...warm, ...work(95, 95)]);
    expect(card?.changed).toBe(true);
    expect(card?.attempt.sets.map((s) => [s.kind, s.loadKg.toString(), s.restSeconds])).toEqual([
      ["warmup", "52.5", 90],
      ["warmup", "72.5", 90],
      ["attempt", "95", 180],
      ["attempt", "95", 0],
    ]);
    expect(card?.attempt.targetKg).toBeNull();
    // The warm-up is not a change, nor are the same working sets.
    expect(changed(work(90, 90, 90, 90))?.changed).toBe(false);
    expect(changed(work(90, 90, 90))?.changed).toBe(true);
    expect(changed(work(90, 90, 90, "92.5"))?.changed).toBe(true);
    expect(changed([...work(90, 90, 90), set("Back squat", 2, 90)])?.changed).toBe(true);
    // Without the feature, a set lighter than the working sets proposed is one of the warm-up.
    const unmarked = changed([...work(60, 90, 90, 90, 90)], { ...plan, warmupEnabled: false });
    expect([unmarked?.changed, unmarked?.attempt.sets[0]?.kind]).toEqual([false, "warmup"]);
    expect(changed([set("Clean", 3, 60)])).toBeNull();
    expect(changed([...work(90), set("Deadlift", 3, 60)])).toBeNull();
    expect(changed([])).toBeNull();
  });

  it("says what to choose rather than a second lift of the same half of the body", () => {
    const seeds = (...names: string[]) =>
      made(forLifts(names)).lifts.map((l) => l.seed) as [Plan["lifts"][0]["seed"], Plan["lifts"][0]["seed"]];
    expect(planLiftsAdvice(...seeds("Back squat", "Deadlift"))).toBe("upper");
    expect(planLiftsAdvice(...seeds("Strict press", "Bench press"))).toBe("lower");
    expect(planLiftsAdvice(...seeds("Back squat", "Clean"))).toBeNull();
    expect(planLiftsAdvice(...seeds("Bench press", "Clean"))).toBeNull();
  });
});

const first: Draw = () => 0;

const move = (
  plan: Plan,
  parts: readonly PartForm[],
  index: number,
  line: number,
  next: MovementChoice | Draw,
  drawn: readonly string[] = [],
) => planMove(plan, parts, index, line, drawn, next, benchmarkCatalogue);

const changed = (result: ReturnType<typeof move>): DrawnPart => {
  if (!result?.part) throw new Error("Nothing changed");
  return result;
};

const choice = (plan: Plan, name: string): MovementChoice => {
  const found = movementChoicesFind(plan.choices, movement(name).id);
  if (!found) throw new Error(`${name} is not a choice`);
  return found;
};

describe("another movement on a line", () => {
  it("brings its own sets, rest, reps, load and target when it is alone in its part", () => {
    const records = [record("Hang power clean", 1, 100, today)];
    const plan = made(forSkills(["double-under"], { records, levels: done("single-under") }));
    const { parts } = planPropose(plan);
    const picked = changed(move(plan, parts, 1, 0, choice(plan, "Bench press")));
    expect(shown(picked.part)).toBe(`4 x Bench press 12, Rest 1:30: ${BASE}`);
    expect(picked.drawn).toEqual([]);
    const back = changed(move(plan, [parts[0] ?? newPartForm(), picked.part], 1, 0, choice(plan, "Hang power clean")));
    expect(shown(back.part)).toBe(`5 x Hang power clean 3 65 kg, Rest 2:00: ${POWER}`);
  });

  it("keeps the sets of a superset, and a text that the athlete wrote", () => {
    const plan = made(forSkills(["ring-row"]));
    const { parts } = planPropose(plan);
    const row = changed(move(plan, parts, 1, 0, choice(plan, "Pendlay row")));
    expect(shown(row.part)).toBe(
      `4 x Pendlay row 12, Bicep curl 12 12,5 kg, Rest 1:30: Superset A · ${BASE} Bicep curl : 12 à 20 reps, car la charge suivante est loin.`,
    );
    const held = changed(move(plan, parts, 1, 1, choice(plan, "Plank")));
    expect(shown(held.part)).toBe(
      "4 x DB Row 12 12,5 kg, Plank 30 s, Rest 1:30: Superset A · Base · 12 à 20 reps, en gardant 1 à 3 reps en réserve. Tenues : 30 à 45 s.",
    );
    const mine = parts.map((p, i) => (i === 1 ? { ...p, description: "Lentement" } : p));
    expect(changed(move(plan, mine, 1, 0, choice(plan, "Pendlay row"))).part.description).toBe("Lentement");
  });

  it("is drawn among those that are not in the session, each once before they come back", () => {
    const plan = made(forSkills(["ring-row"], { records: [bench] }));
    const { parts } = planPropose(plan);
    const inSession = parts.flatMap((p) => p.movements.map(nameOf));
    let now = parts;
    let drawn: readonly string[] = [];
    const names: (string | undefined)[] = [];
    for (let i = 0; i < 40; i++) {
      const next = changed(move(plan, now, 1, 0, (count) => i % count, drawn));
      now = now.map((p, at) => (at === 1 ? next.part : p));
      names.push(nameOf(next.part.movements[0]));
      if (next.drawn.length < drawn.length) break;
      drawn = next.drawn;
    }
    // Every row but the one of the session, then the list starts again.
    expect(new Set(names.slice(0, -1)).size).toBe(names.length - 1);
    expect(inSession).not.toContain(names[0]);
    expect(names.length).toBeGreaterThan(3);
    expect(names.length).toBeLessThan(40);
  });

  it("takes the reps and the sets of its prescription, a superset keeping its sets", () => {
    const plan = made(forSkills(["ring-row"]));
    const { parts } = planPropose(plan);
    const power = changed(move(plan, parts, 1, 0, choice(plan, "Hang power clean")));
    expect(shown(power.part)).toBe(
      `4 x Hang power clean 3, Bicep curl 12 12,5 kg, Rest 1:30: Superset A · Puissance + Base · 3 reps rapides, loin de l'échec. 12 à 20 reps, en gardant 1 à 3 reps en réserve.`,
    );
    expect(changed(move(plan, parts, 1, 0, choice(plan, "Row erg"))).part.reps[0]).toBeNull();
  });

  it("works for the type of the movement it replaces", () => {
    const plan = made(forSkills(["ring-row"], { records: [bench] }));
    const { parts } = planPropose(plan);
    const picked = changed(move(plan, parts, 1, 0, choice(plan, "Bench press"))).part;
    expect(shown(picked)).toBe(`5 x Bench press 3 85 kg, Rest 2:30: ${STRENGTH}`);
    const drawn = changed(move(plan, parts, 1, 0, choice(plan, "DB Row"))).part;
    expect(shown(drawn)).toMatch(/^4 x DB Row 12 .* kg.*, Rest 1:30: Base · /);
  });

  it("counts a part of a single block in times", () => {
    const plan = made(forSkills(["ring-row"], { records: [bench] }));
    const [, part] = planPropose(plan).parts;
    if (!part) throw new Error("No part");
    const rounds = { ...part, times: "1", blockRounds: ["5"], blockOf: [0, 0] };
    const replaced = planReplaced(plan, rounds, 0, choice(plan, "DB Row"), choice(plan, "Pendlay row"));
    expect([replaced.times, replaced.blockRounds, replaced.blockOf]).toEqual(["4", [], []]);
    const two = { ...rounds, blockRounds: ["3", "2"], blockOf: [0, 1] };
    expect(planReplaced(plan, two, 0, choice(plan, "DB Row"), choice(plan, "Pendlay row")).blockRounds).toEqual([
      "3",
      "2",
    ]);
  });

  it("takes the index that the draw gives", () => {
    const plan = made(forSkills(["push-up"], { records: [bench], levels: done("knee-push-up") }));
    const { parts } = planPropose(plan);
    let count = 0;
    move(plan, parts, 1, 0, (of) => {
      count = of;
      return 0;
    });
    const names = Array.from({ length: count }, (_, i) =>
      nameOf(changed(move(plan, parts, 1, 0, () => i)).part.movements[0]),
    );
    expect(new Set(names).size).toBe(count);
    expect(count).toBeGreaterThan(1);
    expect(() => move(plan, parts, 1, 0, () => count)).toThrow(RangeError);
  });

  it("has nothing to draw for a movement that an athlete added", () => {
    const added: Movement = { ...movement("Zercher carry"), id: "added", name: "Towel push", nameKey: "towel push" };
    const plan = made(forSkills(["box-knee-raise"], { added }));
    const { parts } = planPropose(plan);
    const alone = newPartForm({ type: "accessory", times: "3", movements: ["added"], reps: ["10"] });
    expect(planCanDraw(plan, [...parts, alone], parts.length, 0)).toBe(false);
    expect(move(plan, [...parts, alone], parts.length, 0, first, ["Plank"])).toEqual({ part: null, drawn: ["Plank"] });
    const chosen = movementChoicesFind(plan.choices, "added");
    if (!chosen) throw new Error("Not a choice");
    expect(changed(move(plan, parts, 1, 0, chosen)).part.movements[0]).toBe("added");
  });

  it("is refused for a warm-up, a rest, a Force part, or a line or a part that is not there", () => {
    const records = [record("Back squat", 1, 105, today), record("Deadlift", 1, 130, today)];
    const plan = made(forLifts(["Back squat"], { records }));
    const { parts } = planPropose(plan);
    const rest = parts[2]?.movements.length ?? 0;
    for (const [index, line] of [
      [0, 0],
      [1, 0],
      [2, rest - 1],
      [2, 99],
      [2, -1],
      [99, 0],
    ] as const) {
      expect(move(plan, parts, index, line, first)).toBeNull();
    }
    expect(move(plan, parts, 2, 0, choice(plan, "Rest"))).toBeNull();
    expect(planCanDraw(plan, parts, 2, rest - 1)).toBe(false);
    expect(planCanDraw(plan, parts, 99, 0)).toBe(false);
    expect(planDraw(plan, parts, 0, 1, [], first)).toBeNull();
    const broken = parts.map((p, i) => (i === 2 ? { ...p, times: "0" } : p));
    expect(move(plan, broken, 2, 0, first)).toBeNull();
    // For a lift, a support works for strength, and the lift itself is never drawn.
    expect(changed(move(plan, parts, 2, 0, choice(plan, "Deadlift"))).part.reps[0]).toBe("3");
  });
});

describe("the sessions that tell what was lifted", () => {
  const planned: PlannedSet = { movementId: "a" } as PlannedSet;
  const of = (id: string, day: string, more: Partial<Session> = {}) =>
    session(day, [], { id, plannedSets: [planned], ...more });

  it("are the plans done, the most recent first", () => {
    const all = [
      of("old", "2026-12-01"),
      of("morning", "2026-12-10", { performedAt: "08:00:00" }),
      of("evening", "2026-12-10", { performedAt: "18:00:00" }),
      of("written later", "2026-12-10", { performedAt: "18:00:00", createdAt: "2026-12-11T08:00:00.000Z" }),
      of("to come", "2026-12-20", { isPlanned: true }),
      of("not from a plan", "2026-12-12", { plannedSets: [] }),
    ];
    expect(planHistory(all).map((s) => s.id)).toEqual(["written later", "evening", "morning", "old"]);
  });

  it("are thirty at most", () => {
    const all = Array.from({ length: 31 }, (_, i) => of(String(i), `2026-10-${String(i + 1).padStart(2, "0")}`));
    const kept = planHistory(all);
    expect([kept.length, kept.at(-1)?.id]).toEqual([PLAN_HISTORY_SESSIONS, "1"]);
  });
});

describe("a load with half a kilo", () => {
  // The site reads the comma of « 52,5 » as one between thousands and compares 525 kg with the limit of the area, so it
  // leaves out a movement that may be done there. The site is frozen and the app does not repeat it (#1117): the
  // comparison of the plans leaves such loads out, and this test takes their place.
  const lifted = (kg: string) => {
    const { id } = movement("Pendlay row");
    const done = accessory([line("Pendlay row", [12], [quantity("kg", kg)])], { times: 1 });
    const planned = { id: "planned", position: 0, movementId: id, reps: 12, loadKg: Decimal.of(kg), pair: false };
    return session("2026-12-10", [done], {
      plannedSets: [{ ...planned, seconds: null, heldSeconds: null, isWarmup: false }],
    });
  };
  const loadOf = (kg: string) => {
    const plan = made(forSkills(["ring-row"], { history: [lifted(kg)], area: "mvp-mezzanine" }));
    const seed = movementCatalogueFind(movementCatalogue, "pendlay row");
    if (!seed || !plan.area) throw new Error("Not in the seed");
    const load = planBarbellKg(plan.data, seed, PRESCRIPTION_BASE);
    return [load?.toString(), trainingAreaAllows(plan.area, seed, load)];
  };

  it("is compared as it is with the limit of the area", () => {
    expect(loadOf("52.5")).toEqual(["52.5", true]);
    expect(loadOf("60")).toEqual(["60", true]);
    expect(loadOf("62.5")).toEqual(["62.5", false]);
  });
});

describe("the picker of a Renfo for skills", () => {
  const none = newSkillProgress(skillCatalogue, {});
  const keys = (levels: Readonly<Record<string, number>>, ...skillsets: string[]) =>
    skillRenfoSkills(skillCatalogue, newSkillProgress(skillCatalogue, levels), skillsets)?.map((f) =>
      f.skills.map((s) => s.key),
    );

  it("offers the skillsets that have a skill to plan", () => {
    const offered = skillRenfoSkillsets(skillCatalogue, none);
    expect(offered.map((f) => f.skillset.key)).toEqual(["pulling", "pushing", "inversion", "core", "rope", "cardio"]);
    const pulling = skillRenfoSkillsets(
      skillCatalogue,
      newSkillProgress(skillCatalogue, { ...done("ring-row"), "box-pull-up": 1 }),
    )[0];
    expect([pulling?.achieved, pulling?.started]).toEqual([1, 1]);
  });

  it("offers in each the skills that are not locked, the achieved ones last", () => {
    expect(keys(done("ring-row"), "pulling")).toEqual([["box-pull-up", "ring-row"]]);
    expect(keys({}, "pulling", "unknown")).toEqual([["ring-row"]]);
    expect(keys({}, "pulling", "pushing")).toHaveLength(2);
    for (const skillsets of [[], ["legs"], ["pulling", "pushing", "core"]])
      expect(keys({}, ...skillsets)).toBeUndefined();
  });

  it("accepts one or two skills in each skillset chosen, at a place that exists", () => {
    const choose = (skillsets: string[], skills: string[], area = SKILL_RENFO_DEFAULT_AREA) =>
      skillRenfoChoose(skillCatalogue, none, placeCatalogue, { skillsets, skills, area })?.map((s) => s.key);
    expect(choose(["pulling", "pushing"], ["knee-push-up", "ring-row"])).toEqual(["ring-row", "knee-push-up"]);
    expect(choose(["pulling"], ["ring-row"], "home")).toEqual(["ring-row"]);
    expect(choose(["pulling", "pushing"], ["ring-row"])).toBeUndefined();
    expect(choose(["pulling"], ["ring-row", "knee-push-up"])).toBeUndefined();
    expect(choose(["pulling"], [])).toBeUndefined();
    expect(choose([], ["ring-row"])).toBeUndefined();
    expect(choose(["pulling"], ["box-pull-up"])).toBeUndefined();
    expect(choose(["pulling"], ["ring-row"], "garage")).toBeUndefined();
  });
});

// ADR 0074, in the app only.
describe("the warm-up", () => {
  /** Each targeted movement of the warm-up, with its sets. */
  const warmup = (plan: Plan) => {
    const [part] = planPropose(plan).parts;
    if (!part?.warmup) throw new Error("No warm-up");
    return part.movements.slice(1).map((id, i) => {
      const qty = part.qty.find((q) => q.line === i + 1);
      const sets = 1 + part.moreSets.filter((s) => s.line === i + 1).length;
      return `${sets} x ${nameOf(id)} ${part.reps[i + 1] ?? `${qty?.value} ${qty?.unit}`}`;
    });
  };
  const forBench = (...unlocked: string[]) =>
    made(forLifts(["Bench press"], { records: [bench], levels: done(...unlocked) }));
  const all = done(...skillCatalogue.all.map((s) => s.key));

  it("asks for push-ups once they are unlocked, else for an easier version", () => {
    expect(warmup(forBench("knee-push-up", "push-up")).join()).toContain("x Push-up 5");
    const knees = warmup(forBench("knee-push-up")).join();
    expect(knees).toContain("x Knee push-up 5");
    expect(knees).not.toContain("x Push-up");
    const none = warmup(forBench()).join();
    expect(none).toContain("x Scap push-up 10");
    expect(none).not.toMatch(/x (Push-up|Knee push-up)/);
  });

  it("does not take a skill that is only started", () => {
    const levels = { ...done("knee-push-up"), "push-up": 5 };
    const plan = made(forLifts(["Bench press"], { records: [bench], levels }));
    expect(warmup(plan).join()).toContain("x Knee push-up 5");
  });

  it("never holds a skill that is not achieved, nor a Cossack squat without the walking lunge", () => {
    const inTree = new Set(skillCatalogue.all.map((s) => s.name));
    for (const lift of ["Back squat", "Bench press", "Deadlift", "Strict press"]) {
      const lines = warmup(made(forLifts([lift], { records: [record(lift, 1, 100, today)] })));
      const names = lines.map((l) => l.replace(/^\d+ x (.*?) \d.*$/, "$1"));
      expect(names.filter((n) => inTree.has(n) || n === "Cossack squat")).toEqual([]);
    }
  });

  it("asks for air squats before the walking lunge is unlocked", () => {
    const records = [record("Back squat", 1, 100, today)];
    const plan = made(forLifts(["Back squat"], { records, levels: done("air-squat") }));
    expect(warmup(plan)).toEqual(["3 x Glute bridge 10", "3 x Air squat 10"]);
  });

  it("asks for a movement 3 times at most", () => {
    const sets = skillCatalogue.all.flatMap((skill) => {
      const plan = forSkills([skill.key], { levels: all });
      return plan ? warmup(plan).map((l) => Number(l.split(" ")[0])) : [];
    });
    expect(Math.max(...sets)).toBe(3);
  });

  it("keeps the rule of the site for the comparison", () => {
    expect(warmup(asOnTheSite(forBench())).join()).toContain("x Push-up 10");
  });
});

// ADR 0073, in the app only.
describe("the reps of a movement without a load", () => {
  const press = record("Strict press", 1, 50, today);
  const known = (level: number) => ({ ...done("knee-push-up", "push-up"), "pike-push-up": level });
  const forPike = (level: number, more: More = {}, keys = ["pike-push-up"]) =>
    made(
      forSkills(keys, {
        records: [press],
        levels: known(level),
        asked: Object.fromEntries(keys.map((key) => [key, "strength"])),
        warmupEnabled: false,
        ...more,
      }),
    );
  const pike = (plan: Plan) => {
    const part = planPropose(plan).parts.find((p) => p.movements.includes(movement("Pike push-up").id));
    return part ? shown(part) : undefined;
  };
  const doneInPlan = (reps: number, more: Partial<Session> = {}) =>
    session("2026-12-10", [accessory([line("Pike push-up", [reps, 1])])], {
      plannedSets: [{ movementId: movement("Pike push-up").id } as PlannedSet],
      ...more,
    });
  const says = (reps: string) => `Base · Pike push-up : ${reps} reps, d'après ton meilleur enchaînement.`;

  it("start at half of the best, to go up to 15", () => {
    expect(pike(forPike(3))).toBe(`4 x Pike push-up 2, Rest 1:30: ${says("2 à 15")}`);
    expect(pike(forPike(1))).toBe(`4 x Pike push-up 1, Rest 1:30: ${says("1 à 15")}`);
    expect(pike(forPike(10))).toBe(`4 x Pike push-up 5, Rest 1:30: ${says("5 à 15")}`);
  });

  it("are 1 to 3 when none was ever done", () => {
    const levels = done("knee-push-up", "push-up");
    expect(pike(forPike(0, { levels }))).toBe(`4 x Pike push-up 1, Rest 1:30: ${says("1 à 3")}`);
  });

  it("follow the best set done from a plan when it is over the level", () => {
    expect(pike(forPike(3, { history: [doneInPlan(8)] }))).toContain(says("4 à 15"));
    expect(pike(forPike(5, { history: [doneInPlan(2)] }))).toContain(says("3 à 15"));
    expect(pike(forPike(3, { history: [doneInPlan(11)] }))).toContain(says("6 à 15"));
    expect(pike(forPike(3, { history: [doneInPlan(12)] }))).toBe(`4 x Pike push-up 12, Rest 1:30: ${BASE}`);
  });

  it("do not follow a warm-up", () => {
    const warmup = [accessory([line("Pike push-up", [9])], { isWarmup: true })];
    expect(pike(forPike(3, { history: [doneInPlan(9, { parts: warmup })] }))).toContain(says("2 à 15"));
  });

  it("are those of the line only, in a superset", () => {
    const levels = { ...known(3), "ring-row": 3 };
    const plan = forPike(3, { levels }, ["ring-row", "pike-push-up"]);
    expect(pike(plan)).toMatch(/^4 x Pike push-up 2, Bicep curl 12.*Rest 1:30: Superset . · Base · 12 à 20 reps/);
    expect(pike(plan)).toContain("en réserve. Pike push-up : 2 à 15 reps, d'après ton meilleur enchaînement.");
  });

  it("are given to a movement chosen by hand, and taken back from it", () => {
    const plan = forPike(3);
    const { parts } = planPropose(plan);
    const index = parts.findIndex((p) => p.movements.includes(movement("Pike push-up").id));
    const other = changed(move(plan, parts, index, 0, choice(plan, "Dead bug"))).part;
    expect(shown(other)).toBe(`4 x Dead bug 12, Rest 1:30: ${BASE}`);
    const again = parts.map((p, i) => (i === index ? other : p));
    const back = changed(move(plan, again, index, 0, choice(plan, "Pike push-up"))).part;
    expect(shown(back)).toBe(`4 x Pike push-up 2, Rest 1:30: ${says("2 à 15")}`);
  });

  it("stay 12 to 15 for the comparison with the site", () => {
    expect(pike(asOnTheSite(forPike(3)))).toBe(`4 x Pike push-up 12, Rest 1:30: ${BASE}`);
  });
});

// ADR 0077, in the app only.
describe("the warm-up of a PR session", () => {
  const proposed = (levels: Readonly<Record<string, number>>, ...lifts: string[]) => {
    const own = setup({ levels });
    const asked = lifts.map((name) => ({ movementId: movement(name).id, reps: 1 }));
    let ids = 0;
    const plan = prPlanOf({ ...own.data, movements: [...movements.values()] }, asked, () => `id-${++ids}`);
    if (!plan) throw new Error("The choice is refused");
    const [warmup, ...others] = prPlanProposal(own, plan.picks);
    const names = warmup?.movements.map((id) => [...movements.values()].find((m) => m.id === id)?.name);
    return { warmup, names, others, picks: plan.picks };
  };

  it("comes before the parts of the lifts, which do not change", () => {
    const { warmup, others, picks } = proposed({}, "Back squat", "Bench press");
    expect([warmup?.type, warmup?.warmup]).toEqual(["accessory", true]);
    expect(others.map((p) => [p.type, p.lifts, p.sets.map((s) => [s.reps, s.load, s.warmup])])).toEqual(
      prPlanParts(picks, true).map((p) => [p.type, p.lifts, p.sets.map((s) => [s.reps, s.load, s.warmup])]),
    );
  });

  it("follows the lifts and what the athlete has unlocked", () => {
    const pushUp = { "push-up": skillFull(skillCatalogueGet(skillCatalogue, "push-up")) };
    expect(proposed(pushUp, "Bench press").names).toContain("Push-up");
    expect(proposed({}, "Bench press").names).not.toContain("Push-up");
    expect(proposed(pushUp, "Back squat").names).not.toContain("Push-up");
  });
});
