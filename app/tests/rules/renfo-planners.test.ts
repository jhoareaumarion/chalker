import { describe, expect, it } from "vitest";
import { Decimal } from "../../src/rules/decimal";
import { movementKeyOf } from "../../src/rules/movement";
import { movementCatalogueFind, type SeedMovement, seedMovementGesture } from "../../src/rules/movement-catalogue";
import { movementCatalogueOfSkill } from "../../src/rules/movement-catalogue-rules";
import { type TrainingArea, trainingAreaAllows } from "../../src/rules/place-catalogue";
import {
  PRESCRIPTION_BASE,
  PRESCRIPTION_LIFT,
  PRESCRIPTION_POWER,
  PRESCRIPTION_STRENGTH,
  type Prescription,
} from "../../src/rules/renfo-planner";
import * as planner from "../../src/rules/renfo-planner-rules";
import { type Skill, skillCatalogueGet } from "../../src/rules/skill-catalogue";
import { newSkillProgress } from "../../src/rules/skill-progress";
import { compare } from "../comparison/compare";
import { movementCatalogue as movements, placeCatalogue, skillCatalogue as tree } from "../comparison/made-up";

const { all: seeds } = movements;

const seed = (name: string): SeedMovement => {
  const found = movementCatalogueFind(movements, movementKeyOf(name));
  if (!found) throw new Error(`${name} is not in the seed`);
  return found;
};

const skill = (key: string) => skillCatalogueGet(tree, key);

const ofSkill = (of: Skill) => movementCatalogueOfSkill(movements, of);

const same = (kg: Decimal | number): planner.LiftMaxes =>
  Object.fromEntries(seeds.filter((m) => m.isLift).map((m) => [movementKeyOf(m.name), Decimal.of(kg.toString())]));

const at = (area: TrainingArea | null, maxes: planner.LiftMaxes): planner.AreaFilter | null =>
  area && {
    area,
    barbellKg: (movement, prescription) => {
      const own = maxes[movementKeyOf(movement.name)];
      if (movement.isLift) return own ? planner.renfoPlannerLoad(own, prescription, true) : null;
      const reference = planner.RENFO_PLANNER_BARBELL_REFERENCES[movement.name];
      const max = reference && maxes[movementKeyOf(reference.lift)];
      return max ? planner.renfoPlannerBarbellLoad(max, reference.share, prescription, true) : null;
    },
  };

// The texts of RenfoPlanners.cs.
const loadText = (kg: Decimal) => kg.round(2, "awayFromZero").toString();

const joined = (loads: readonly (Decimal | null)[]) => loads.map((kg) => (kg ? loadText(kg) : "-")).join(" ");

const text = (p: Prescription) =>
  `${p.sets} x ${p.reps} (${p.minReps}-${p.maxReps}) at ${p.loadShare}, rest ${p.restSeconds}, set ${p.setSeconds}${p.superset ? ", superset" : ""}`;

const capital = (kind: string) => kind.charAt(0).toUpperCase() + kind.slice(1);

const practiceText = (found: planner.PlannedPractice | null) =>
  found &&
  `${found.movement}, ${found.practice.skillKey} ${capital(found.practice.kind)} ${found.practice.instruction ?? "-"}: ${text(found.prescription)}`;

const bits = <T>(items: readonly T[], test: (item: T) => boolean) => items.map((i) => (test(i) ? 1 : 0)).join("");

const written = ({ seconds, lifts, blocks }: planner.RenfoProposal) => ({
  seconds,
  lifts: lifts.map((l) => ({
    lift: l.lift,
    max: l.oneRepMaxKg,
    prescription: text(l.prescription),
    sets: l.sets.map((s) => `${s.reps} x ${loadText(s.loadKg)}${s.isWarmup ? " warm-up" : ""}`),
  })),
  blocks: blocks.map((b) => ({ ...b, prescription: text(b.prescription) })),
});

interface Steps {
  from: Decimal;
  step: Decimal;
  count: number;
}

const sweep = ({ from, step, count }: Steps) => Array.from({ length: count }, (_, i) => step.times(i).plus(from));

const TYPES = ["base", "strength", "transfer"] as const;

interface Athlete {
  rule: "athlete";
  maxes: planner.LiftMaxes;
  levels: Record<string, number>;
  area: TrainingArea | null;
  warmup: number;
  setup: number;
  bar: Decimal;
  keys: string[];
  asked: Record<string, string>;
  lifts: string[];
  liftMaxes: planner.LiftMaxes;
  again: number;
}

type Input =
  | { rule: "constants" }
  | { rule: "prescriptions"; maxes: planner.LiftMaxes }
  | { rule: "strong"; movement: string; lift: string; loads: Steps }
  | { rule: "loads"; prescription: Prescription; loads: Steps; odd: Decimal[] }
  | { rule: "liftParts"; lift: string; bar: Decimal; loads: Steps; odd: Decimal[] }
  | { rule: "liftPart"; lift: string; max: Decimal; bar: Decimal }
  | { rule: "practicePrescriptions"; kinds: planner.PracticeKind[]; best: number }
  | { rule: "practice"; skill: string; area: TrainingArea }
  | { rule: "choose"; keys: string[]; levels: Record<string, number> }
  | { rule: "chooseLifts"; names: string[] }
  | { rule: "typeOf"; types: planner.RenfoTypes; movements: string[] }
  | { rule: "for"; skills: string[]; types: planner.RenfoTypes; sameMax: Decimal; levels: Record<string, number> }
  | { rule: "proposedType"; skill: Skill; level: number }
  | { rule: "forLifts"; lift: string; others: string[]; sameMax: Decimal }
  | Athlete;

compare("renfo-planners", (input: Input) => {
  switch (input.rule) {
    case "constants":
      return {
        limits: [
          planner.RENFO_PLANNER_MAX_SKILLSETS,
          planner.RENFO_PLANNER_MAX_SKILLS_PER_SKILLSET,
          planner.RENFO_PLANNER_MAX_MOVEMENTS,
          planner.RENFO_PLANNER_MAX_LIFTS,
          planner.RENFO_PLANNER_LIFT_CAP_MINUTES,
          planner.RENFO_PLANNER_MAX_LOADED_IN_TRANSFER,
          planner.RENFO_PLANNER_MAX_BLOCKS,
          planner.RENFO_PLANNER_MAX_BLOCKS_PER_MUSCLE,
          planner.RENFO_PLANNER_MAX_SECONDS,
        ],
        bells: planner.RENFO_PLANNER_BELL_REFERENCES,
        barbells: planner.RENFO_PLANNER_BARBELL_REFERENCES,
        holds: planner.RENFO_PLANNER_HOLD_ESTIMATES,
        held: seeds.filter(planner.renfoPlannerIsHeld).map((m) => m.name),
        canTransfer: tree.all.filter(planner.renfoPlannerCanTransfer).map((s) => s.key),
        warmupSets: Array.from({ length: 16 }, (_, i) => planner.renfoPlannerWarmupSets(i)),
      };
    case "prescriptions": {
      const { maxes } = input;
      const short = new Map([
        [PRESCRIPTION_STRENGTH, "S"],
        [PRESCRIPTION_POWER, "P"],
        [PRESCRIPTION_BASE, "B"],
      ]);
      return {
        movements: TYPES.map((type) =>
          seeds.map((m) => short.get(planner.renfoPlannerPrescriptionOf(m, type, maxes))).join(""),
        ),
        strong: bits(seeds, (m) => planner.renfoPlannerCanTakeStrength(m, maxes)),
        skills: bits(tree.all, (s) => planner.renfoPlannerSkillCanTakeStrength(s, movements, maxes)),
      };
    }
    case "strong":
      return bits(sweep(input.loads), (kg) =>
        planner.renfoPlannerCanTakeStrength(seed(input.movement), { [input.lift]: kg }),
      );
    case "loads": {
      const { prescription } = input;
      const loads = [...sweep(input.loads), ...input.odd];
      return {
        load: joined(loads.map((kg) => planner.renfoPlannerLoad(kg, prescription, true))),
        barbell: ["0.65", "0.9", "1.05"].map((share) =>
          joined(loads.map((kg) => planner.renfoPlannerBarbellLoad(kg, Decimal.of(share), prescription, true))),
        ),
        bells: (["dumbbell", "kettlebell"] as const).map((kind) =>
          ["0.1", "0.25", "0.4", "0.45"].map((share) => {
            const reference = { lift: "Bench press", share: Decimal.of(share), pair: false };
            return joined(loads.map((kg) => planner.renfoPlannerBellLoad(kg, reference, kind, prescription)));
          }),
        ),
      };
    }
    case "liftParts":
      return [...sweep(input.loads), ...input.odd].map((kg) =>
        joined(
          planner
            .renfoPlannerLiftPartOf(seed(input.lift), kg, input.bar)
            .sets.slice(0, 3)
            .map((s) => s.loadKg),
        ),
      );
    case "liftPart":
      return planner.renfoPlannerLiftPartOf(seed(input.lift), input.max, input.bar);
    case "practicePrescriptions":
      return input.kinds.map((kind) =>
        Array.from({ length: input.best + 1 }, (_, best) => text(planner.renfoPlannerPracticePrescription(kind, best))),
      );
    case "practice": {
      const practised = skill(input.skill);
      return [0, ...practised.levels].map((level) => {
        const progress = newSkillProgress(tree, level === 0 ? {} : { [practised.key]: level });
        return [
          practiceText(planner.renfoPlannerPracticeOf(practised, progress, movements, undefined, ofSkill)),
          practiceText(
            planner.renfoPlannerPracticeOf(
              practised,
              progress,
              movements,
              (m) => trainingAreaAllows(input.area, m),
              ofSkill,
            ),
          ),
        ];
      });
    }
    case "choose":
      return {
        chosen:
          planner.renfoPlannerChoose(input.keys, tree, newSkillProgress(tree, input.levels))?.map((s) => s.key) ?? null,
        skillsets: planner.renfoPlannerSkillsets(input.keys, tree, movements),
      };
    case "chooseLifts":
      return planner.renfoPlannerChooseLifts(input.names, movements)?.map((l) => l.name) ?? null;
    case "typeOf": {
      const skills = Object.keys(input.types).map(skill);
      return input.movements.map((name) =>
        [null, "Overhead shrug", "Push press", "Bicep curl"].map((replaced) =>
          planner.renfoPlannerTypeOf(name, skills, input.types, replaced),
        ),
      );
    }
    case "for":
      return written(
        planner.renfoPlannerFor(
          input.skills.map(skill),
          movements,
          600,
          120,
          input.types,
          same(input.sameMax),
          newSkillProgress(tree, input.levels),
          null,
          ofSkill,
          true, // as the site (ADR 0073)
        ),
      );
    case "proposedType": {
      const progress = newSkillProgress(tree, { [input.skill.key]: input.level });
      return {
        proposed: planner.renfoPlannerProposedType(input.skill, progress, movements, same(100)),
        transfer: planner.renfoPlannerCanTransfer(input.skill),
      };
    }
    case "forLifts": {
      const maxes = same(input.sameMax);
      return [[input.lift], ...input.others.map((other) => [input.lift, other])].map((lifts) =>
        written(planner.renfoPlannerForLifts(lifts.map(seed), movements, maxes, maxes, Decimal.of(20))),
      );
    }
    case "athlete":
      return athlete(input);
  }
});

function athlete({ maxes, warmup, setup, bar, keys, asked, liftMaxes, again, ...input }: Athlete) {
  const progress = newSkillProgress(tree, input.levels);
  const here = at(input.area, maxes);
  const chosen = planner.renfoPlannerChoose(keys, tree, progress) ?? [];
  const types = planner.renfoPlannerTypes(chosen, progress, movements, maxes, asked);
  const skills = planner.renfoPlannerFor(chosen, movements, warmup, setup, types, maxes, progress, here, ofSkill, true);
  const lifted = planner.renfoPlannerChooseLifts(input.lifts, movements) ?? [];
  const lifts = planner.renfoPlannerForLifts(lifted, movements, maxes, liftMaxes, bar, warmup, setup, here);
  const inSkills = planner.renfoProposalMovements(skills);
  const inLifts = planner.renfoProposalMovements(lifts);
  const drawn = (from: string[]) =>
    again === 0 ? [] : [...new Set(from)].filter((_, i) => again === 2 || i % 2 === 0);
  const forSkills = drawn(chosen.flatMap((s) => [...s.supportedBy, ...s.regressions].map((x) => x.movement)));
  const forLifts = drawn(lifted.flatMap((l) => l.supportedBy.map((x) => x.movement)));
  const draws = ({ blocks }: planner.RenfoProposal, draw: (name: string, superset: boolean) => unknown) =>
    blocks.flatMap((b) => b.movements.map((name) => draw(name, b.movements.length > 1)));
  return {
    offered: tree.skillsets.map((f) =>
      planner
        .renfoPlannerOffered(f, progress)
        .map((s) => s.key)
        .join(" "),
    ),
    chosen: chosen.map((s) => s.key),
    proposed: planner.renfoPlannerTypes(chosen, progress, movements, maxes),
    types,
    skills: written(skills),
    inSkills,
    skillDraws: draws(skills, (name, superset) =>
      planner.renfoPlannerAlternatives(
        name,
        chosen,
        tree,
        movements,
        inSkills,
        forSkills,
        superset,
        types,
        maxes,
        progress,
        here,
        ofSkill,
      ),
    ),
    lifts: written(lifts),
    inLifts,
    liftDraws: draws(lifts, (name, superset) =>
      planner.renfoPlannerAlternativesForLifts(name, lifted, movements, inLifts, forLifts, maxes, superset, here),
    ),
  };
}

// RenfoPlannerTests.cs, RenfoPlannerAreaTests.cs and RenfoPlannerLiftTests.cs. What only repeats a value of the cases above
// is left out, as are the tests of the form, of the warm-up movements and of the estimates.

const HEAVY = same(100);

const nobody = newSkillProgress(tree, {});

interface Asked {
  types?: planner.RenfoTypes;
  maxes?: planner.LiftMaxes;
  levels?: Record<string, number>;
  setup?: number;
  here?: planner.AreaFilter | null;
}

const propose = (keys: readonly string[], { types = {}, maxes = {}, levels, setup = 120, here = null }: Asked = {}) =>
  planner.renfoPlannerFor(
    keys.map(skill),
    movements,
    600,
    setup,
    types,
    maxes,
    levels ? newSkillProgress(tree, levels) : null,
    here,
    ofSkill,
  );

const names = (proposal: planner.RenfoProposal) => planner.renfoProposalMovements(proposal);

const parts = (proposal: planner.RenfoProposal) => proposal.blocks.map((b) => [b.movements.join("+"), b.prescription]);

const gesture = (name: string) => seedMovementGesture(seed(name));

const principal = (name: string) => seed(name).muscles.principal;

const share = (a: string, b: string) => principal(a).some((muscle) => principal(b).includes(muscle));

const lengthOf = ({ blocks, lifts }: planner.RenfoProposal, setup = 120) =>
  [
    ...lifts.map((l) => l.sets.map((s) => 30 + (s.isWarmup ? 90 : l.prescription.restSeconds)).reduce((a, b) => a + b)),
    ...blocks.map(({ movements: { length }, prescription: p }) => p.sets * (length * p.setSeconds + p.restSeconds)),
  ].reduce((total, seconds) => total + setup + seconds, 0);

describe("RenfoPlannerTests", () => {
  it("the choices tried give a proposal within the rules", () => {
    // Every skill and every two skills of a skillset, then each skill with one of every other skillset.
    const choices = tree.all.flatMap((a, i) => [
      [a],
      ...tree.all.slice(i + 1).flatMap((b, j) => (a.skillset === b.skillset || j % 7 === 0 ? [[a, b]] : [])),
    ]);
    const typings: ((i: number) => planner.RenfoType)[] = [
      () => "base",
      () => "strength",
      (i) => (i % 2 ? "strength" : "base"),
    ];
    for (const chosen of choices) {
      for (const typing of typings) {
        const types = Object.fromEntries(chosen.map((s, i) => [s.key, typing(i)]));
        const proposal = propose(
          chosen.map((s) => s.key),
          { types, maxes: HEAVY },
        );
        const listed = names(proposal);
        const gestures = listed.map(gesture);
        const { blocks } = proposal;
        const spareless = blocks.filter((b) => b.movements.length === 1 && b.prescription === PRESCRIPTION_STRENGTH);
        const perMuscle = blocks.flatMap((b) => [...new Set(b.movements.flatMap(principal))]);
        const label = `${JSON.stringify(types)}: ${listed}`;
        expect(listed.length <= 6 && new Set(gestures).size === listed.length, label).toBe(true);
        expect(blocks.length >= 1 && blocks.length <= 3, label).toBe(true);
        expect(proposal.seconds, label).toBe(lengthOf(proposal));
        expect(proposal.seconds + 600 <= 3600 + (spareless.length === 3 ? 60 : 0), label).toBe(true);
        expect(
          perMuscle.every((muscle) => perMuscle.filter((m) => m === muscle).length <= 2),
          label,
        ).toBe(true);
        for (const s of chosen) {
          expect(
            s.supportedBy.some((x) => gestures.includes(gesture(x.movement))),
            label,
          ).toBe(true);
        }
        for (const {
          movements: [a = "", b],
          prescription,
        } of blocks) {
          expect(b === undefined || (prescription.superset && (blocks.length === 3 || !share(a, b))), label).toBe(true);
        }
      }
    }
  });

  it("a longer rest between parts counts in the estimate", () => {
    const usual = propose(["ring-row"]);
    expect(propose(["ring-row"], { setup: 300 }).seconds).toBe(usual.seconds + usual.blocks.length * 180);
  });

  it("two movements of the same principal muscle are not paired", () => {
    expect(propose(["kipping-handstand-push-up"]).blocks.map((b) => b.movements)).toEqual([
      ["Strict press"],
      ["Push press"],
    ]);
  });

  it("one movement of a family of variants is proposed, that of the first skill", () => {
    expect(names(propose(["push-up"]))).toEqual(["Bench press"]);
    expect(names(propose(["strict-handstand-push-up"]))).toEqual(["Strict press", "Push press"]);
    const both = names(propose(["wall-walk", "handstand-walk"]));
    expect(both).toContain("Strict press");
    expect(both).not.toContain("DB Strict press");
  });

  it("a power movement is alone, before the base parts", () => {
    const proposal = propose(["double-under"]);
    expect(parts(proposal)).toEqual([
      ["Hang power clean", PRESCRIPTION_POWER],
      ["Push jerk", PRESCRIPTION_POWER],
      ["Standing calf raise", PRESCRIPTION_BASE],
    ]);
    expect(proposal.seconds).toBe(2 * (120 + 5 * 150) + 120 + 4 * 135);
  });

  it.each([
    ["Bench press", "strength", 100, PRESCRIPTION_STRENGTH],
    ["Bench press", "transfer", 100, PRESCRIPTION_STRENGTH],
    ["Bench press", "base", 100, PRESCRIPTION_BASE],
    ["Bench press", "strength", null, PRESCRIPTION_BASE],
    ["Pendlay row", "strength", 100, PRESCRIPTION_STRENGTH],
    ["Pendlay row", "strength", null, PRESCRIPTION_BASE],
    ["DB Row", "strength", 58, PRESCRIPTION_STRENGTH],
    ["DB Row", "strength", 59, PRESCRIPTION_BASE],
    ["DB Row", "strength", 20, PRESCRIPTION_BASE],
    ["KB Row", "strength", 83, PRESCRIPTION_STRENGTH],
    ["KB Row", "strength", 84, PRESCRIPTION_BASE],
    ["Bicep curl", "strength", 50, PRESCRIPTION_BASE],
    ["Farmer carry", "strength", 60, PRESCRIPTION_BASE],
    ["KB Bottom-up press", "strength", 100, PRESCRIPTION_BASE],
    ["Hang power clean", "base", null, PRESCRIPTION_POWER],
  ] as const)("%s for %s with a 1RM of %s kg", (name, type, kg, expected) => {
    expect(planner.renfoPlannerPrescriptionOf(seed(name), type, kg === null ? {} : same(kg))).toBe(expected);
  });

  it("a skill in strength takes the first variant that can take it, a skill in base the first", () => {
    const strength = { "ring-row": "strength" } as const;
    expect(parts(propose(["ring-row"], { types: strength, maxes: HEAVY }))).toEqual([
      ["Pendlay row", PRESCRIPTION_STRENGTH],
      ["Bicep curl", PRESCRIPTION_BASE],
    ]);
    expect(parts(propose(["ring-row"], { types: strength, maxes: { "bench press": Decimal.of(50) } }))).toEqual([
      ["DB Row", PRESCRIPTION_STRENGTH],
      ["Bicep curl", PRESCRIPTION_BASE],
    ]);
    const usual = [["DB Row+Bicep curl", PRESCRIPTION_BASE]];
    expect(parts(propose(["ring-row"], { types: strength }))).toEqual(usual);
    expect(parts(propose(["ring-row"], { types: { "ring-row": "base" }, maxes: HEAVY }))).toEqual(usual);
  });

  it("the variant of a skill in strength wins over that of a skill in base", () => {
    const types = { "ring-row": "base", "strict-pull-up": "strength" } as const;
    const proposal = propose(["ring-row", "strict-pull-up"], { types, maxes: HEAVY });
    expect(names(proposal)).not.toContain("DB Row");
    expect(proposal.blocks[0]).toMatchObject({ prescription: PRESCRIPTION_STRENGTH });
    expect(proposal.blocks[0]?.movements).toContain("Pendlay row");
  });

  it.each([
    ["ring-row", null, true, "strength"],
    ["ring-row", null, false, "base"],
    ["ring-row", 3, true, "transfer"],
    ["ring-row", 10, true, "base"],
    ["wall-walk", 1, true, "transfer"],
    ["wall-walk", 2, false, "transfer"],
    ["wall-walk", 3, true, "base"],
    ["burpee", 2, true, "base"],
    ["single-under", null, true, "base"],
    ["double-under", 1, true, "base"],
  ] as const)("the type proposed for %s at level %s, with 1RMs %s", (key, level, loaded, expected) => {
    const progress = newSkillProgress(tree, level === null ? {} : { [key]: level });
    const maxes = loaded ? HEAVY : {};
    expect(planner.renfoPlannerProposedType(skill(key), progress, movements, maxes)).toBe(expected);
  });

  it.each([
    ["ring-row", "base", true, "base"],
    ["ring-row", "strength", true, "strength"],
    ["ring-row", "strength", false, "base"],
    ["ring-row", "transfer", false, "transfer"],
    ["burpee", "transfer", false, "base"],
    ["ring-row", "Strength", true, "strength"],
    ["single-under", "strength", true, "strength"],
    ["single-under", "", true, "base"],
  ] as const)("%s asked in « %s », with 1RMs %s", (key, asked, loaded, expected) => {
    const wanted = { [key]: asked, unknown: "strength" };
    expect(planner.renfoPlannerTypes([skill(key)], nobody, movements, loaded ? HEAVY : {}, wanted)).toEqual({
      [key]: expected,
    });
  });

  it("a skill in transfer opens with its practice, then up to two loaded movements", () => {
    const types = { "strict-pull-up": "transfer" } as const;
    const { blocks } = propose(["strict-pull-up"], { types, maxes: HEAVY, levels: { "strict-pull-up": 2 } });
    const [first, ...others] = blocks;
    expect(first).toMatchObject({ movements: ["Strict pull-up"], practice: { kind: "skill" } });
    expect(others.every((b) => b.practice === null)).toBe(true);
    expect([1, 2]).toContain(others.flatMap((b) => b.movements).length);
    const [unloaded] = propose(["wall-walk"], { types: { "wall-walk": "transfer" }, levels: {} }).blocks;
    expect(unloaded?.movements).toEqual([skill("wall-walk").regressions[0]?.movement]);
  });

  it("every practice of a skill in transfer has its skillset", () => {
    for (const practised of tree.all.filter(planner.renfoPlannerCanTransfer)) {
      const skillsets = planner.renfoPlannerSkillsets([practised.key], tree, movements);
      for (const name of [ofSkill(practised)?.name ?? "", ...practised.regressions.map((r) => r.movement)]) {
        expect(skillsets[movementKeyOf(name)], `${practised.key}: ${name}`).toBe(practised.skillset);
      }
    }
  });

  it("the die replaces a practice by another regression of its skill", () => {
    const { regressions } = skill("strict-pull-up");
    const [first = "", ...others] = regressions.map((r) => r.movement);
    const types = { "strict-pull-up": "transfer" } as const;
    expect(
      planner.renfoPlannerAlternatives(
        first,
        [skill("strict-pull-up")],
        tree,
        movements,
        [first],
        [],
        false,
        types,
        HEAVY,
        nobody,
        null,
        ofSkill,
      ).names,
    ).toEqual(others);
  });

  const draw = (
    current: string,
    keys: readonly string[],
    session: readonly string[],
    drawn: readonly string[] = [],
    superset = false,
    types: planner.RenfoTypes = {},
    maxes: planner.LiftMaxes = {},
  ) => {
    const chosen = keys.map(skill);
    const args = [
      current,
      chosen,
      tree,
      movements,
      session,
      drawn,
      superset,
      types,
      maxes,
      null,
      null,
      ofSkill,
    ] as const;
    const { names: found, restarted } = planner.renfoPlannerAlternatives(...args);
    return { names: found.toSorted(), restarted };
  };

  it("a drawn movement is a variant, then from the chosen skills, then of the same principal muscle", () => {
    expect(draw("DB Row", ["ring-row"], ["DB Row", "Bicep curl"]).names).toEqual([
      "Barbell row",
      "KB Row",
      "Pendlay row",
      "Plate row",
      "Snatch Grip Bent over Row",
    ]);
    const rows = ["Barbell row", "DB Row", "Pendlay row", "Plate row", "Snatch Grip Bent over Row"];
    const similar = draw("KB Row", ["ring-row"], ["KB Row", "Bicep curl"], rows);
    expect(similar.restarted).toBe(false);
    expect(similar.names.length).toBeGreaterThan(0);
    expect(similar.names.every((n) => gesture(n) !== gesture("KB Row") && share(n, "KB Row"))).toBe(true);
    const over = draw("KB Row", ["ring-row"], ["KB Row", "Bicep curl"], [...rows, ...similar.names]);
    expect(over).toEqual({ names: rows, restarted: true });
  });

  it("in a superset the die only offers movements of its prescription", () => {
    const jumps = ["single-under", "double-under"];
    expect(draw("Standing calf raise", jumps, []).names).toEqual([
      "Back squat",
      "Hang power clean",
      "Push jerk",
      "Push press",
    ]);
    expect(draw("Standing calf raise", jumps, [], [], true).names).toEqual(["Back squat", "Push press"]);
    const strength = { "ring-row": "strength" } as const;
    expect(draw("Pendlay row", ["ring-row"], [], [], true, strength, HEAVY).names).toEqual(["Barbell row"]);
    expect(draw("Bicep curl", ["ring-row"], [], [], true, strength, HEAVY).names).toEqual(["DB Row", "KB Row"]);
  });

  it("the skills offered are the started, then the available, then the achieved ones; none without a Renfo", () => {
    const offered = (skillset: string, levels: Record<string, number>) =>
      tree.skillsets
        .filter((f) => f.key === skillset)
        .flatMap((f) => planner.renfoPlannerOffered(f, newSkillProgress(tree, levels)).map((s) => s.key));
    expect(offered("pulling", { "ring-row": 10, "strict-pull-up": 1 })).toEqual([
      "strict-pull-up",
      "box-pull-up",
      "ring-row",
    ]);
    expect(offered("legs", {})).toEqual([]);
    expect(offered("legs", { "air-squat": 20 })).toEqual(["box-pistol-squat"]);
  });

  it("every bell or barbell movement that is proposed has a reference lift, or none on purpose", () => {
    const supports = [...tree.all, ...seeds].flatMap((x) => x.supportedBy.map((s) => seed(s.movement)));
    const using = (...tools: string[]) =>
      [
        ...new Set(
          supports.filter((m) => !m.isLift && m.implements?.some((i) => tools.includes(i))).map((m) => m.name),
        ),
      ].toSorted();
    const bells = Object.keys(planner.RENFO_PLANNER_BELL_REFERENCES);
    const barbells = Object.keys(planner.RENFO_PLANNER_BARBELL_REFERENCES);
    expect(using("dumbbell", "kettlebell")).toEqual(
      [...bells, "DB Prone overhead raise", "KB Bottom-up press"].toSorted(),
    );
    expect(using("barbell")).toEqual([...barbells, "Overhead lunge"].toSorted());
  });
});

describe("RenfoPlannerAreaTests", () => {
  const area = (key: string, maxes: planner.LiftMaxes) =>
    at(placeCatalogue.all.flatMap((p) => p.areas).find((a) => a.key === key) ?? null, maxes);

  it("the floor changes nothing, and elsewhere every movement can be done", () => {
    for (const { key, noRenfo } of tree.all) {
      const types = { [key]: "strength" } as const;
      expect(propose([key], { types, maxes: HEAVY, here: area("mvp-floor", HEAVY) })).toEqual(
        propose([key], { types, maxes: HEAVY }),
      );
      for (const here of noRenfo ? [] : [area("home", HEAVY), area("mvp-mezzanine", HEAVY)]) {
        for (const { movements: found, prescription } of propose([key], { types, maxes: HEAVY, here }).blocks) {
          expect(here && found.every((n) => planner.areaFilterAllows(here, seed(n), prescription)), key).toBe(true);
        }
      }
    }
  });

  it("a fallback is proposed only where no other movement can be done, and nothing when nothing can", () => {
    const fallbacks = skill("strict-pull-up").fallbacks.map((f) => f.movement);
    const home = names(propose(["strict-pull-up"], { maxes: HEAVY, here: area("home", HEAVY) }));
    expect(home.length).toBeGreaterThan(0);
    expect(home.every((n) => fallbacks.includes(n))).toBe(true);
    const floor = names(propose(["strict-pull-up"], { maxes: HEAVY, here: area("mvp-floor", HEAVY) }));
    expect(floor.some((n) => fallbacks.includes(n))).toBe(false);
    expect(propose(["rope-foot-lock"], { maxes: HEAVY, here: area("home", HEAVY) }).blocks).toEqual([]);
  });
});

describe("RenfoPlannerLiftTests", () => {
  const forLifts = (lifts: readonly string[], maxes: planner.LiftMaxes, liftMaxes = maxes) =>
    planner.renfoPlannerForLifts(lifts.map(seed), movements, maxes, liftMaxes, Decimal.of(20));

  it("a lift opens with its Force part, then its supports, never one of its family", () => {
    const maxes = { "back squat": Decimal.of(105), "front squat": Decimal.of(90) };
    const proposal = forLifts(["Back squat"], maxes);
    const [lift] = proposal.lifts;
    expect(lift?.prescription).toBe(PRESCRIPTION_LIFT);
    expect(lift?.sets.map((s) => [s.reps, s.loadKg.toString(), s.isWarmup])).toEqual([
      [5, "52.5", true],
      [3, "72.5", true],
      ...Array.from({ length: 4 }, () => [3, "90", false]),
    ]);
    expect(names(proposal)[0]).toBe("Back squat");
    expect(names(proposal)).toContain("DB Bulgarian split squat");
    expect(names(proposal)).not.toContain("Front squat");
  });

  it("a lift needs a 1RM to be loaded from, which its supports do not use", () => {
    expect(() => forLifts(["Back squat"], {})).toThrow(RangeError);
    const records = { deadlift: Decimal.of(130) };
    const from = (kg: number) =>
      forLifts(["Bench press", "Deadlift"], records, { ...records, "bench press": Decimal.of(kg) });
    expect(from(35).blocks).toEqual(from(100).blocks);
    expect(from(35).lifts[0]?.sets).not.toEqual(from(100).lifts[0]?.sets);
  });

  it("two lifts are proposed in the order chosen, with a superset of one support of each", () => {
    const kg = { "back squat": Decimal.of(105), deadlift: Decimal.of(130), "bench press": Decimal.of(80) };
    const proposal = forLifts(["Back squat", "Deadlift"], kg);
    expect(proposal.lifts.map((l) => l.lift)).toEqual(["Back squat", "Deadlift"]);
    expect(parts(proposal)).toEqual([["DB Bulgarian split squat+Barbell row", PRESCRIPTION_STRENGTH]]);
    expect(proposal.seconds).toBe(lengthOf(proposal));
    // A movement that supports both is proposed once.
    expect(forLifts(["Bench press", "Strict press"], HEAVY).blocks.flatMap((b) => b.movements)).toEqual(["Bar dip"]);
  });

  it("the die draws from the supports of the chosen lifts first, never one of their families", () => {
    const draw = (lifts: string[], session: string[], drawn: string[]) =>
      planner.renfoPlannerAlternativesForLifts(
        "DB Bulgarian split squat",
        lifts.map(seed),
        movements,
        session,
        drawn,
        HEAVY,
      );
    expect(draw(["Back squat"], ["Back squat", "Romanian deadlift"], [])).toEqual({
      names: ["Hip extension", "Plank"],
      restarted: false,
    });
    const supports = ["Farmer carry", "Hip extension", "Hip thrust", "Plank", "Romanian deadlift"];
    expect(draw(["Back squat", "Deadlift"], ["Barbell row"], []).names.toSorted()).toEqual(supports);
    const then = draw(["Back squat", "Deadlift"], ["Barbell row"], supports);
    expect(then.restarted).toBe(false);
    expect(then.names.length).toBeGreaterThan(0);
    expect(then.names.some((n) => ["squat", "name:deadlift", "row"].includes(gesture(n)))).toBe(false);
  });
});

// ADR 0073, in the app only: the site proposes it again.
describe("the practice of a skill in transfer", () => {
  const maxes = same(50);
  const levels = { "knee-push-up": 10, "push-up": 10, "pike-push-up": 3 };
  const twice = (keys: readonly string[], known: Record<string, number>) => {
    const types = Object.fromEntries(keys.map((key) => [key, "transfer" as const]));
    const all = names(propose(keys, { types, maxes, levels: known }));
    return { all, repeated: all.filter((name, i) => all.indexOf(name) !== i) };
  };

  it("is not proposed again when it supports its own skill", () => {
    const { all, repeated } = twice(["pike-push-up"], levels);
    expect(repeated).toEqual([]);
    expect(all).toEqual(["Pike push-up", "Strict press"]);
  });

  it("is not proposed again when it is a regression that supports the skill", () => {
    const { all, repeated } = twice(["box-pike-push-up"], { ...levels, "pike-push-up": 10 });
    expect(repeated).toEqual([]);
    expect(all[0]).toBe("Pike push-up");
  });

  it("is never proposed again, whatever the skill", () => {
    for (const { key } of tree.all.filter(planner.renfoPlannerCanTransfer)) {
      for (const level of [0, 1]) expect(twice([key], level ? { [key]: 1 } : {}).repeated, key).toEqual([]);
    }
  });
});
