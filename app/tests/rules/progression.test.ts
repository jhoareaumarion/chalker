import { describe, expect, it } from "vitest";
import { newAthlete } from "../../src/rules/athlete";
import { addDays, type Day } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { newMovementChoices } from "../../src/rules/movement-choices";
import { planReplaced } from "../../src/rules/plan-draw";
import { planLoad } from "../../src/rules/plan-loads";
import { type Plan, planForSkills, planPropose, planRepsOf, planWhy } from "../../src/rules/plan-proposal";
import {
  PRESCRIPTION_BASE,
  PRESCRIPTION_POWER,
  PRESCRIPTION_STRENGTH,
  type Prescription,
} from "../../src/rules/renfo-planner";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session } from "../../src/rules/session";
import { newSkillProgress } from "../../src/rules/skill-progress";
import { planTexts } from "../../src/texts/texts";
import {
  accessory,
  line,
  movement,
  movementCatalogue,
  movements,
  newId,
  quantity,
  record,
  session,
  skillCatalogue,
} from "../comparison/made-up";

// The reps go up, then the load (#1371, ADR 0075).

const TODAY = "2026-12-24";

interface Known {
  records?: readonly RepMaxRecord[];
  levels?: Readonly<Record<string, number>>;
  today?: Day;
}

function planOf(history: readonly Session[], { records = [], levels = {}, today = TODAY }: Known = {}): Plan {
  const plan = planForSkills(
    {
      data: { catalogue: movementCatalogue, movements, records, history, today },
      choices: newMovementChoices(movements.values(), movementCatalogue),
      tree: skillCatalogue,
      progress: newSkillProgress(skillCatalogue, levels),
      athlete: newAthlete(),
      warmupEnabled: false,
      text: planTexts,
    },
    ["ring-row"],
    {},
    null,
  );
  if (!plan) throw new Error("no plan");
  return plan;
}

interface Did {
  /** Planned, in each set. */
  reps: number;
  /** Done in each set; those planned unless they are given. */
  done?: readonly number[];
  kg?: number | string;
  /** The load of each set, when they differ. */
  loads?: readonly number[];
  sets?: number;
  reserve?: number;
  more?: Partial<Session>;
}

/** A plan with one movement, done. */
function did(name: string, day: Day, { reps, done, kg, loads, sets = 4, reserve, more }: Did): Session {
  const own = done ?? Array.from({ length: sets }, () => reps);
  const loadOf = (i: number) => loads?.[i] ?? kg;
  const quantitiesOf = (i: number) => {
    const load = loadOf(i);
    return load === undefined ? [] : [quantity("kg", String(load))];
  };
  return session(
    day,
    own.map((count, i) => accessory([line(name, [count], quantitiesOf(i))])),
    {
      plannedSets: Array.from({ length: sets }, (_, position) => ({
        id: newId(),
        position,
        movementId: movement(name).id,
        reps,
        loadKg: kg === undefined ? null : Decimal.of(String(kg)),
        pair: false,
        seconds: null,
        heldSeconds: null,
        isWarmup: false,
        ...(reserve !== undefined && position === sets - 1 && { repsInReserve: reserve }),
      })),
      ...more,
    },
  );
}

/** « 13 × 60 », the reps and the load proposed. */
function proposed(plan: Plan, name: string, prescription: Prescription = PRESCRIPTION_BASE): string {
  const load = planLoad(plan.data, movement(name), prescription);
  return `${planRepsOf(plan, name, prescription).reps}${load ? ` × ${load.value}` : ""}`;
}

/** What follows these sessions, the most recent first, with why. */
function after(name: string, sessions: readonly Did[], prescription = PRESCRIPTION_BASE, known: Known = {}) {
  const history = sessions.map((one, i) => did(name, addDays("2026-12-20", -i), one));
  const plan = planOf(history, known);
  return [proposed(plan, name, prescription), planWhy(plan, name, prescription)];
}

describe("the next time in base, with a bar", () => {
  const bench = (...sessions: Did[]) => after("Bench press", sessions);

  it("asks for one rep more when every set was done, with 2 in reserve or no answer", () => {
    expect(bench({ reps: 12, kg: 60 })).toEqual(["13 × 60", "+1 rep : tout réussi la dernière fois"]);
    expect(bench({ reps: 12, kg: 60, reserve: 2 })[0]).toBe("13 × 60");
    // From the fewest done, up to the top.
    expect(bench({ reps: 12, kg: 60, done: [15, 14, 13, 13] })[0]).toBe("14 × 60");
    expect(bench({ reps: 12, kg: 60, done: [16, 15, 15, 14] })[0]).toBe("15 × 60");
  });

  it("asks for the same with 0 or 1 in reserve", () => {
    expect(bench({ reps: 13, kg: 60, reserve: 1 })).toEqual(["13 × 60", "Comme la dernière fois : 1 rep en réserve"]);
    expect(bench({ reps: 13, kg: 60, reserve: 0 })).toEqual([
      "13 × 60",
      "Comme la dernière fois : aucune rep en réserve",
    ]);
  });

  it("asks for a step of load when every set was at the top, with 1 in reserve or no answer", () => {
    const up = ["12 × 62,5", "+2,5 kg : 15 reps à chaque série la dernière fois"];
    expect(bench({ reps: 15, kg: 60 })).toEqual(up);
    expect(bench({ reps: 15, kg: 60, reserve: 1 })).toEqual(up);
    expect(bench({ reps: 12, kg: 60, done: [15, 15, 16, 15] })).toEqual(up);
    expect(bench({ reps: 15, kg: 60, reserve: 0 })[0]).toBe("15 × 60");
    expect(bench({ reps: 15, kg: 75 })[0]).toBe("12 × 80");
  });

  it("asks for the same after reps or a set short of the plan", () => {
    const same = ["14 × 60", "Comme la dernière fois : des reps ou une série en moins"];
    expect(bench({ reps: 14, kg: 60, done: [14, 14, 13, 12] })).toEqual(same);
    expect(bench({ reps: 14, kg: 60, done: [14, 14, 14] })).toEqual(same);
    expect(bench({ reps: 15, kg: 60, done: [15, 15, 15] })[0]).toBe("15 × 60");
  });

  it("steps down only the second time in a row under the target, at the same load", () => {
    const miss = { reps: 13, kg: 60, done: [13, 12, 11, 10] };
    expect(bench(miss)).toEqual(["13 × 60", "Comme la dernière fois : une série sous la cible"]);
    expect(bench(miss, miss)).toEqual(["13 × 57,5", "−2,5 kg : sous la cible deux fois de suite"]);
    expect(bench(miss, { reps: 12, kg: 60 }, miss)[0]).toBe("13 × 60");
    expect(bench({ ...miss, kg: "57.5" }, miss, miss)[0]).toBe("13 × 57,5");
    // Nothing under the empty bar.
    expect(bench({ ...miss, kg: 20 }, { ...miss, kg: 20 })[0]).toBe("13 × 20");
  });

  it("goes on from the load held when there were several, with the same reps", () => {
    const [next, why] = bench({ reps: 13, kg: 60, done: [13, 13, 13, 9], loads: [60, 60, 60, 70] });
    expect(next).toBe("13 × 60");
    expect(why).toBe("Plusieurs charges la dernière fois : on repart de ce que tu as tenu");
  });

  it("steps up from the heaviest of several loads when every set was at the top", () => {
    expect(bench({ reps: 15, kg: 60, done: [15, 15, 15, 15], loads: [55, 55, 60, 60] })[0]).toBe("12 × 62,5");
  });

  it("passes over a session lightened by the nights", () => {
    expect(bench({ reps: 12, kg: 45, more: { adjustment: "lighten" } }, { reps: 14, kg: 60 })[0]).toBe("15 × 60");
  });

  it("starts again when the last time was in strength", () => {
    const records = [record("Bench press", 1, 100, "2026-12-01")];
    expect(after("Bench press", [{ reps: 5, kg: 85 }], PRESCRIPTION_BASE, { records })).toEqual(["12 × 65", null]);
  });
});

describe("the next time with a dumbbell or a kettlebell", () => {
  it("goes up to 20 reps before the next one, then to the reps of the same effort", () => {
    expect(after("DB Row", [{ reps: 15, kg: 10 }])[0]).toBe("16 × 10");
    expect(after("DB Row", [{ reps: 20, kg: 10 }])).toEqual([
      "12 × 12,5",
      "+2,5 kg : 20 reps à chaque série la dernière fois",
    ]);
    expect(after("Russian kettlebell swing", [{ reps: 20, kg: 24 }])[0]).toBe("10 × 32");
  });

  it("has the bottom of its target at the reps planned after a large step", () => {
    const plan = planOf([did("Russian kettlebell swing", "2026-12-20", { reps: 20, kg: 24 })]);
    expect(planRepsOf(plan, "Russian kettlebell swing", PRESCRIPTION_BASE)).toMatchObject({ reps: 10, minReps: 10 });
    // Ten reps were asked for: nine are under the target, ten are not.
    expect(after("Russian kettlebell swing", [{ reps: 10, kg: 32 }])[0]).toMatch(/^11 × 32/);
    expect(after("Russian kettlebell swing", [{ reps: 10, kg: 32, done: [10, 10, 9, 9] }])[1]).toContain(
      "sous la cible",
    );
  });

  it("stays at the top with the heaviest one", () => {
    const [next, why] = after("Russian kettlebell swing", [{ reps: 15, kg: 32 }]);
    expect([next, why]).toEqual(["15 × 32", "Comme la dernière fois : 15 reps, le haut de la cible"]);
  });
});

describe("the next time in strength", () => {
  const records = [record("Back squat", 1, 100, "2026-12-01")];
  const squat = (...sessions: Did[]) => after("Back squat", sessions, PRESCRIPTION_STRENGTH, { records });

  it("starts at 3 reps and goes up to 6, then in load", () => {
    expect(squat()).toEqual(["3 × 85", null]);
    expect(squat({ reps: 3, kg: 85 })[0]).toBe("4 × 85");
    expect(squat({ reps: 6, kg: 85 })[0]).toBe("3 × 90");
    expect(squat({ reps: 6, kg: 60 })[0]).toBe("4 × 62,5");
  });

  it("goes on from the 5 reps of a plan made before", () => {
    expect(squat({ reps: 5, kg: 85 })[0]).toBe("6 × 85");
  });
});

describe("the next time without a load", () => {
  const pike = (level: number, ...sessions: Did[]) =>
    after("Pike push-up", sessions, PRESCRIPTION_BASE, { levels: { "pike-push-up": level } });

  it("goes up from half of the best to 15 reps, and stays there", () => {
    expect(pike(8)).toEqual(["4", null]);
    expect(pike(8, { reps: 4 })).toEqual(["5", "+1 rep : tout réussi la dernière fois"]);
    expect(pike(8, { reps: 4, reserve: 1 })[0]).toBe("4");
    expect(pike(20, { reps: 14 })[0]).toBe("15");
    expect(pike(20, { reps: 15 })).toEqual(["15", "Comme la dernière fois : 15 reps, le haut de la cible"]);
  });

  it("is never under what the best gives, and says no more that it is as the last time", () => {
    expect(pike(10, { reps: 3 })).toEqual(["5", "+2 reps : tout réussi la dernière fois"]);
    expect(pike(10, { reps: 3, reserve: 1 })).toEqual(["5", null]);
  });

  it("stays the same when it was missed, twice too: there is no load to lower", () => {
    const miss = { reps: 6, done: [6, 6, 5, 4] };
    expect(pike(8, miss, miss)[0]).toBe("6");
  });

  it("goes up in the same way when it is no skill", () => {
    expect(after("Dead bug", [{ reps: 12 }])[0]).toBe("13");
  });
});

it("a power movement keeps its reps and says nothing", () => {
  const records = [record("Hang power clean", 1, 100, "2026-12-01")];
  expect(after("Hang power clean", [{ reps: 3, kg: 60 }], PRESCRIPTION_POWER, { records })).toEqual(["3 × 65", null]);
});

it("a movement chosen on the proposal has the reps and the load of a proposed one", () => {
  const plan = planOf([did("Pendlay row", "2026-12-20", { reps: 13, kg: 50 })]);
  const parts = planPropose(plan).parts;
  const [part] = parts;
  const [row, old] = ["Pendlay row", "DB Row"].map((name) => plan.choices.byId.get(movement(name).id));
  if (!part || !row || !old) throw new Error("nothing proposed");
  const changed = planReplaced(plan, part, 0, row, old);
  expect(changed.reps[0]).toBe("14");
  expect(changed.qty.find((q) => q.line === 0)?.value).toBe("50");
});

// Followed to the letter, the run is enough to progress.
describe("sessions done to the letter", () => {
  /** What the proposals of these many sessions ask, each done as written. */
  function followed(name: string, count: number, prescription: Prescription, known: Known, reserve?: number) {
    let history: readonly Session[] = [];
    const asked: string[] = [];
    for (let i = 0; i < count; i++) {
      const plan = planOf(history, known);
      const { reps } = planRepsOf(plan, name, prescription);
      const load = planLoad(plan.data, movement(name), prescription);
      asked.push(proposed(plan, name, prescription));
      const one = {
        reps,
        sets: prescription.sets,
        ...(load && { kg: load.value.replace(",", ".") }),
        ...(reserve !== undefined && { reserve }),
      };
      history = [did(name, addDays("2026-10-01", 3 * i), one), ...history];
    }
    return asked;
  }
  const bench = { records: [record("Bench press", 1, "92.5", "2026-09-01")] };

  it("a bar goes from 12 to 15 reps, then up by 2.5 kg", () => {
    expect(followed("Bench press", 9, PRESCRIPTION_BASE, bench)).toEqual([
      "12 × 60",
      "13 × 60",
      "14 × 60",
      "15 × 60",
      "12 × 62,5",
      "13 × 62,5",
      "14 × 62,5",
      "15 × 62,5",
      "12 × 65",
    ]);
  });

  it("strength goes from 3 to 6 reps, then up", () => {
    const squat = { records: [record("Back squat", 1, 100, "2026-09-01")] };
    expect(followed("Back squat", 6, PRESCRIPTION_STRENGTH, squat, 3)).toEqual([
      "3 × 85",
      "4 × 85",
      "5 × 85",
      "6 × 85",
      "3 × 90",
      "4 × 90",
    ]);
  });

  it("a movement without a load goes up to 15 reps", () => {
    const asked = followed("Pike push-up", 14, PRESCRIPTION_BASE, { levels: { "pike-push-up": 8 } });
    expect(asked.slice(0, 3)).toEqual(["4", "5", "6"]);
    expect(asked.slice(-3)).toEqual(["15", "15", "15"]);
  });

  it("nothing goes up while the athlete says that nothing is left", () => {
    expect(new Set(followed("Bench press", 5, PRESCRIPTION_BASE, bench, 0))).toEqual(new Set(["12 × 60"]));
  });
});

describe("a heavy day (ADR 0075, section 6)", () => {
  /** The sessions, the most recent first, the first one done on a heavy day. */
  const afterHeavy = (name: string, sessions: readonly Did[], prescription = PRESCRIPTION_BASE) => {
    const history = sessions.map((one, i) => did(name, addDays("2026-12-20", -i), one));
    const plan = planOf(history);
    const heavy = { ...plan, data: { ...plan.data, heavyDays: new Set([history[0]?.id ?? ""]) } };
    return proposed(heavy, name, prescription);
  };
  const bench = (...sessions: Did[]) => afterHeavy("Bench press", sessions);
  const miss = { reps: 13, kg: 60, done: [13, 12, 11, 10] };

  it("is no miss: the time before tells", () => {
    expect(bench(miss, miss)).toBe("13 × 60");
    expect(bench(miss, { reps: 12, kg: 60 })).toBe("13 × 60");
    expect(bench({ ...miss, kg: "62.5" }, { reps: 15, kg: 60 })).toBe("12 × 62,5");
  });

  it("leaves the plan as it was when nothing before tells, or only the other prescription", () => {
    expect(bench(miss)).toBe("13 × 60");
    expect(bench(miss, { reps: 5, kg: 85 })).toBe("13 × 60");
  });

  it("does not start from a load that was lowered that day", () => {
    expect(bench({ reps: 12, kg: "62.5", loads: [50, 50, 50, 50] }, { reps: 15, kg: 60 })).toBe("12 × 62,5");
    expect(bench({ reps: 12, kg: "62.5", loads: [50, 50, 50, 50] })).toBe("12 × 62,5");
  });

  it("counts what went well", () => {
    expect(bench({ reps: 12, kg: 60 }, miss)).toBe("13 × 60");
    expect(bench({ reps: 15, kg: 60 })).toBe("12 × 62,5");
  });
});

describe("the time between two rises of load (ADR 0076)", () => {
  const waits = (days: number) =>
    `Même charge encore ${days} jour${days === 1 ? "" : "s"}, pour tes tendons et tes articulations`;

  /** What is asked `today`, after sessions given by their day, the most recent first. */
  const on = (
    today: Day,
    name: string,
    sessions: readonly (readonly [Day, Did])[],
    prescription = PRESCRIPTION_BASE,
    heavy: readonly number[] = [],
  ) => {
    const history = sessions.map(([day, one]) => did(name, day, one));
    const plan = planOf(history, { today });
    const heavyDays = new Set(heavy.map((i) => history[i]?.id ?? ""));
    const dated = { ...plan, data: { ...plan.data, heavyDays } };
    return [proposed(dated, name, prescription), planWhy(dated, name, prescription)];
  };
  const top = (kg: number): Did => ({ reps: 15, kg });

  it("keeps the top of the target until 28 days after the last rise", () => {
    const history = [
      ["2026-12-10", top(62.5)],
      ["2026-12-01", { reps: 12, kg: 62.5 }],
      ["2026-11-28", top(60)],
    ] as const;
    expect(on("2026-12-12", "Bench press", history)).toEqual(["15 × 62,5", waits(17)]);
    expect(on("2026-12-28", "Bench press", history)).toEqual(["15 × 62,5", waits(1)]);
    expect(on("2026-12-29", "Bench press", history)[0]).toBe("12 × 65");
  });

  it("lets the reps go up meanwhile", () => {
    const history = [
      ["2026-12-01", { reps: 12, kg: 62.5 }],
      ["2026-11-28", top(60)],
    ] as const;
    expect(on("2026-12-03", "Bench press", history)[0]).toBe("13 × 62,5");
  });

  it("does not wait after a first time done as planned", () => {
    expect(on("2026-12-03", "Bench press", [["2026-12-01", top(60)]])[0]).toBe("12 × 62,5");
  });

  it("counts a load that the athlete raised on their own, and starts from it", () => {
    const raised = { ...top(60), loads: [70, 70, 70, 70] };
    expect(on("2026-12-03", "Bench press", [["2026-12-01", raised]])).toEqual(["15 × 70", waits(26)]);
    const later = [
      ["2026-12-05", top(70)],
      ["2026-12-01", raised],
    ] as const;
    expect(on("2026-12-06", "Bench press", later)).toEqual(["15 × 70", waits(23)]);
  });

  it("holds a session done with several loads too", () => {
    const several = { ...top(60), loads: [60, 60, 65, 65] };
    expect(on("2026-12-03", "Bench press", [["2026-12-01", several]])).toEqual(["15 × 65", waits(26)]);
  });

  it("never makes a step down wait", () => {
    const miss = { reps: 13, kg: 62.5, done: [13, 12, 11, 10] };
    const history = [
      ["2026-12-04", miss],
      ["2026-12-02", miss],
      ["2026-12-01", top(60)],
    ] as const;
    expect(on("2026-12-05", "Bench press", history)[0]).toBe("13 × 60");
  });

  it("does not take the way back from a lowered load for a rise", () => {
    const back = (first: Did) =>
      [
        ["2026-12-20", top(60)],
        ["2026-12-18", first],
        ["2026-12-16", top(60)],
      ] as const;
    const nights = back({ reps: 12, kg: 45, more: { adjustment: "lighten" } });
    expect(on("2026-12-21", "Bench press", nights)[0]).toBe("12 × 62,5");
    const heavy = back({ ...top(60), loads: [50, 50, 50, 50] });
    expect(on("2026-12-21", "Bench press", heavy, PRESCRIPTION_BASE, [1])[0]).toBe("12 × 62,5");
  });

  it("does not compare base with strength", () => {
    const history = [
      ["2026-12-20", { reps: 6, kg: 85 }],
      ["2026-12-18", top(60)],
    ] as const;
    expect(on("2026-12-21", "Bench press", history, PRESCRIPTION_STRENGTH)[0]).toBe("3 × 90");
  });

  it("holds the next dumbbell and the next kettlebell", () => {
    const bell = (reps: number, kg: number, before: number) =>
      [
        ["2026-12-20", { reps, kg }],
        ["2026-12-18", { reps, kg: before }],
      ] as const;
    expect(on("2026-12-21", "DB Row", bell(20, 12.5, 10))).toEqual(["20 × 12,5", waits(27)]);
    expect(on("2026-12-21", "Russian kettlebell swing", bell(20, 24, 20))).toEqual(["20 × 24", waits(27)]);
  });

  it("holds the load of a hold, and says why", () => {
    const held = (day: Day, kg: number, seconds = 45) => {
      const name = "Front rack hold";
      const set = {
        id: newId(),
        position: 0,
        movementId: movement(name).id,
        reps: null,
        loadKg: Decimal.of(String(kg)),
      };
      return session(day, [accessory([line(name, [null], [quantity("kg", String(kg))])])], {
        plannedSets: [{ ...set, pair: false, seconds: 30, heldSeconds: seconds, isWarmup: false }],
      });
    };
    const ask = (today: Day, ...history: Session[]) => {
      const plan = planOf(history, { today });
      const load = planLoad(plan.data, movement("Front rack hold"), PRESCRIPTION_BASE);
      return [load?.value, planWhy(plan, "Front rack hold", PRESCRIPTION_BASE)];
    };
    const history = [held("2026-12-20", 50), held("2026-12-18", 47.5)];
    expect(ask("2026-12-21", ...history)).toEqual(["50", waits(27)]);
    expect(ask("2027-01-17", ...history)).toEqual(["52,5", null]);
    expect(ask("2026-12-21", held("2026-12-20", 50, 20), ...history.slice(1))[0]).toBe("47,5");
  });

  // The fastest case, of section 2 of the ADR: every set done, no answer, the first day as planned.
  describe("12 weeks done to the letter", () => {
    const START = "2026-09-07";
    const gained = (weekdays: readonly number[], kg: number, reps: number, prescription: Prescription) => {
      const first = { reps, kg, sets: prescription.sets };
      let history: readonly Session[] = [did("Bench press", START, first)];
      const loads = [kg];
      const rises: number[] = [];
      const days = Array.from({ length: 12 }, (_, week) => weekdays.map((d) => 7 * week + d)).flat();
      for (const day of days.slice(1)) {
        const today = addDays(START, day);
        const plan = planOf(history, { today });
        const load = Number(planLoad(plan.data, movement("Bench press"), prescription)?.value.replace(",", "."));
        const one = { reps: planRepsOf(plan, "Bench press", prescription).reps, kg: load, sets: prescription.sets };
        if (load > (loads.at(-1) ?? 0)) rises.push(day);
        loads.push(load);
        history = [did("Bench press", today, one), ...history].slice(0, 30);
      }
      for (const [i, day] of rises.entries()) if (i > 0) expect(day - (rises[i - 1] ?? 0)).toBeGreaterThanOrEqual(28);
      return (loads.at(-1) ?? 0) - kg;
    };

    it.each([
      ["one", [0], [7.5, 5, 5]],
      ["two", [0, 3], [7.5, 7.5, 7.5]],
      ["three", [0, 2, 4], [7.5, 7.5, 7.5]],
    ] as const)("at %s a week", (_, weekdays, gains) => {
      expect([
        gained(weekdays, 50, 5, PRESCRIPTION_STRENGTH),
        gained(weekdays, 60, 3, PRESCRIPTION_STRENGTH),
        gained(weekdays, 60, 12, PRESCRIPTION_BASE),
      ]).toEqual(gains);
    });
  });
});
