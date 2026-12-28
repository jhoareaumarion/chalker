import { describe, expect, it } from "vitest";
import { renfoTargetOf } from "../../src/rules/renfo-target";
import type { RunAdjustment } from "../../src/rules/run-model";
import { runScale } from "../../src/rules/run-progress";
import { runStepView } from "../../src/rules/run-screen";
import type { SessionPart } from "../../src/rules/session";
import { planTexts } from "../../src/texts/texts";
import { accessory, line, quantity } from "../comparison/made-up";
import { runWords } from "./run-words";
import { Runner, runOf } from "./runs";

const base = (most = 15) => planTexts("Plan.Part.Reps", "12", String(most));
const strength = planTexts("Plan.Part.Reps", "3", "6");
const power = planTexts("Plan.Part.Power", "3");
const far = (name: string) => planTexts("Plan.Part.Reps.Far", name, "12", "20");
const best = (name: string) => planTexts("Plan.Part.Reps.Best", name, "4", "8");

const of = (description: string | null, movement: string, reps: number) => {
  const target = renfoTargetOf(description, movement, reps, planTexts);
  return target && [target.minReps, target.maxReps];
};

describe("the target that a part says", () => {
  it("is the usual one, in base and in strength", () => {
    expect(of(`Base · ${base()}`, "Bench press", 13)).toEqual([12, 15]);
    expect(of(`Force · ${strength}`, "Back squat", 4)).toEqual([3, 6]);
  });

  it("is the movement's own when it is named", () => {
    const said = `Superset A · Base · ${base()} ${far("Bicep curl")} ${best("Pike push-up")}`;
    expect(of(said, "Bicep curl", 12)).toEqual([12, 20]);
    expect(of(said, "Pike push-up", 4)).toEqual([4, 8]);
    expect(of(said, "Pendlay row", 12)).toEqual([12, 15]);
  });

  it("goes by the reps planned when a part has two types", () => {
    const said = `Superset A · Force + Base · ${strength} ${base()}`;
    expect(of(said, "Pendlay row", 5)).toEqual([3, 6]);
    expect(of(said, "Ring row", 12)).toEqual([12, 15]);
    expect(of(said, "Ring row", 9)).toBeNull();
  });

  it("stays when the athlete changed the reps of the plan", () => {
    expect(of(base(), "Bench press", 10)).toEqual([12, 15]);
  });

  it("is not there for a text that says none", () => {
    expect(of(null, "Ring row", 12)).toBeNull();
    expect(of("4 séries de 12 à 15 reps", "Ring row", 12)).toBeNull();
    expect(of(planTexts("Plan.Part.Practice.Easier", "3", "5"), "Ring row", 4)).toBeNull();
  });
});

describe("the target in the run", () => {
  const press = line("Bench press", [13], [quantity("kg", 60)]);
  const begin = (part: SessionPart, adjustment: RunAdjustment | null = null) =>
    Runner.begin(runOf([part], { adjustment }));
  const shown = ({ plan, progress }: Runner) => runStepView(runWords, plan, progress).target;

  it("is shown under the name of a set", () => {
    expect(shown(begin(accessory([press], { description: base() })))).toBe("Cible : 12 à 15 reps");
  });

  it("is that of each movement of a superset", () => {
    const row = line("DB Row", [14], [quantity("kg", "17.5")]);
    const run = begin(accessory([press, row], { times: 2, description: `${base()} ${far("DB Row")}` }));
    expect(shown(run)).toBe("Cible : 12 à 15 reps");
    expect(shown(run.to(1))).toBe("Cible : 12 à 20 reps par bras");
  });

  it("is not there for a Renfo that says none, a power movement, a hold, a warm-up or a lightened session", () => {
    expect(shown(begin(accessory([press])))).toBe("");
    expect(shown(begin(accessory([line("Hang power clean", [3])], { description: `${base()} ${power}` })))).toBe("");
    expect(shown(begin(accessory([line("Plank", [null], [quantity("second", 30)])], { description: base() })))).toBe(
      "",
    );
    expect(shown(begin(accessory([press], { description: base(), isWarmup: true })))).toBe("");
    expect(shown(begin(accessory([press], { description: base() }), "lighten"))).toBe("");
    expect(shown(begin(accessory([press], { description: base() }), "lightenWod"))).toBe("Cible : 12 à 15 reps");
  });

  it("is not that of a variant", () => {
    const run = begin(accessory([line("Pull-up", [12])], { description: base() }));
    expect(shown(run)).toBe("Cible : 12 à 15 reps");
    expect(shown(run.do((plan, progress) => runScale(plan, progress, -1)))).not.toContain("Cible");
  });
});
