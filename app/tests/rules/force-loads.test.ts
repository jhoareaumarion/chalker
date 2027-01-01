import { describe, expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { automaticPrsOffers } from "../../src/rules/automatic-prs";
import { Decimal } from "../../src/rules/decimal";
import { sessionAgainPartsOf } from "../../src/rules/filled-entry";
import { forceTypingOf } from "../../src/rules/force-typing";
import { newMovementChoices } from "../../src/rules/movement-choices";
import {
  partTextContents,
  partTextCopied,
  partTextHeading,
  partTextScore,
  partTextTitle,
} from "../../src/rules/part-text";
import { runBlocks } from "../../src/rules/run-model";
import type { Session, StrengthPart, StrengthSet } from "../../src/rules/session";
import { partFormFrom, partFormToFields } from "../../src/rules/session-form";
import { sessionInputValidate } from "../../src/rules/session-input";
import { newRunResult, sessionRunFinish } from "../../src/rules/session-run-finish";
import { sessionRunSteps } from "../../src/rules/session-run-steps";
import { type StepsPart, type StepsSetLine, sessionStepsOf } from "../../src/rules/session-steps";
import { stepsEntryRead } from "../../src/rules/steps-draft";
import { newStepsEntry } from "../../src/rules/steps-flow";
import { newStepsPart, stepsKeepSets, stepsPartForm } from "../../src/rules/steps-rules";
import { stepsLoadSaid, stepsTitleOf } from "../../src/rules/steps-text";
import { words } from "../../src/screens/entry/source";
import { benchmarkCatalogue, movementCatalogue, movements, newId, session, set, strength } from "../comparison/made-up";
import { runWords } from "./run-words";

// A Force part entered by its max, of the app only (ADR 0078).

const choices = newMovementChoices(movements.values(), movementCatalogue);
const source = {
  movement: (id: string) => choices.byId.get(id) ?? null,
  figure: () => "",
  max: () => ({ max: "150", estimated: false }),
  attempt: () => null,
};
const deadlift = (loads: readonly (number | null)[], more: Partial<StrengthSet> = {}): StrengthSet[] =>
  loads.map((kg) => ({
    ...set("Deadlift", 1, String(kg ?? 1)),
    ...more,
    loadKg: kg === null ? null : Decimal.of(String(kg)),
  }));
const LOADS = [100, null, 120, null, null, 130, null, 140];
const byMax = strength(deadlift(LOADS), { capSeconds: 990, setRestSeconds: 90 });

const stepsOf = (part: StrengthPart): StepsPart => {
  const [step] = sessionStepsOf(session("2026-12-18", [part]), source) ?? [];
  if (!step) throw new Error("No part");
  return step;
};
const linesOf = (part: StepsPart) => part.blocks[0]?.lines as readonly StepsSetLine[];
const savedOf = (form: ReturnType<typeof stepsPartForm>) => {
  const at = "2026-12-18T18:30:00";
  const fields = [partFormToFields(form, choices)];
  return sessionInputValidate(at, null, fields, at, false, false, benchmarkCatalogue, newId);
};
const partOf = (of: { readonly parts: readonly Session["parts"][number][] } | null) => of?.parts[0] as StrengthPart;
const loadsOf = ({ sets }: StrengthPart) => sets.map(({ loadKg }) => loadKg && Number(loadKg.toString()));

describe("Sets whose loads differ", () => {
  it("are told in one line with their max, the loads in order in a copied text", () => {
    expect(partTextContents(runWords, byMax, movements)).toEqual(["Deadlift 8 × 1, max 140 kg"]);
    expect(partTextScore(runWords, byMax, movements)).toBe("Deadlift 140 kg");
    const copied = partTextCopied(runWords, session("2026-12-18", [byMax]), movements, () => null);
    expect(copied).toContain("FORCE ≈ 17′ · repos 1:30");
    expect(copied).toContain("- 8 × 1, max 140 kg : 100 · — · 120 · — · — · 130 · — · 140 kg");
  });

  it("have for max a load that was lifted, and none when it is not known", () => {
    const failed = strength([...deadlift([140, 145]), ...deadlift([155], { failed: true })]);
    expect(partTextContents(runWords, failed, movements)).toEqual(["Deadlift 3 × 1, max 145 kg"]);
    expect(partTextScore(runWords, failed, movements)).toBe("Deadlift 145 kg");
    const unknown = strength(deadlift([null, null]));
    expect(partTextContents(runWords, unknown, movements)).toEqual(["Deadlift 2 × 1"]);
    expect(partTextScore(runWords, unknown, movements)).toBe("Deadlift");
  });

  it("make a record of a load that is noted only", () => {
    const lifts = new Set<string>();
    const offers = automaticPrsOffers([session("2026-12-18", [byMax])], [], lifts);
    expect(offers.map((offer) => String(offer.set.loadKg))).toEqual(["140"]);
    expect(automaticPrsOffers([session("2026-12-18", [strength(deadlift([null, null]))])], [], lifts)).toEqual([]);
  });

  it("are one line of the entry, and are saved again as they were", () => {
    const step = stepsOf(byMax);
    expect(linesOf(step)).toMatchObject([
      { sets: "8", reps: "1", load: "", loads: ["100", "", "120", "", "", "130", "", "140"] },
    ]);
    expect(linesOf(step).map((line) => stepsLoadSaid(line, words))).toEqual(["max 140 kg"]);
    for (const form of [stepsPartForm(step, false), partFormFrom(byMax, movements)]) {
      const { value, errors } = savedOf(form);
      expect(errors).toEqual([]);
      expect(loadsOf(partOf(value))).toEqual(LOADS);
      expect(partOf(value)).toMatchObject({ capSeconds: 990, setRestSeconds: 90 });
    }
  });

  it("are done again another day as they were", () => {
    const again = sessionAgainPartsOf(
      session("2026-12-18", [byMax]),
      movements,
      { choices, source, benchmarks: benchmarkCatalogue },
      "2026-12-18T18:00:00.000Z",
      "2026-12-18T19:00:00",
      newId,
    );
    expect(again?.[0]).toMatchObject({ setRest: "90" });
    expect(again?.[0] && linesOf(again[0])).toMatchObject([
      { sets: "8", loads: ["100", "", "120", "", "", "130", "", "140"] },
    ]);
  });

  it("stay apart by their reps, their marks and their %", () => {
    const sets = [
      ...deadlift([60, 80], { isWarmup: true }),
      ...deadlift([100, 120]),
      ...deadlift([130], { failed: true }),
      ...deadlift([112.5, 112.5], { prescribedPercent: 75 }),
      ...deadlift([115], { prescribedPercent: 75 }),
    ];
    expect(linesOf(stepsOf(strength(sets))).map((line) => [line.sets, line.loads ?? line.load])).toEqual([
      ["2", ["60", "80"]],
      ["2", ["100", "120"]],
      ["1", "130"],
      ["2", "112,5"],
      ["1", "115"],
    ]);
  });
});

describe("Sets being kept", () => {
  const line = (loads: readonly string[], more: Partial<StepsSetLine> = {}): StepsSetLine => ({
    ...{ sets: String(loads.length), reps: "1", pct: "75", load: "90", failed: false, reserve: null, warm: false },
    typing: forceTypingOf(loads),
    ...more,
  });
  const kept = (given: StepsSetLine) => stepsKeepSets(newStepsPart("strength"), given, null);

  it("have one load each, or the same, or none, and no %", () => {
    expect(kept(line(["100", " 120.5 ", ""])).line).toMatchObject({ pct: "", load: "", loads: ["100", "120,5", ""] });
    const same = kept(line(["100", "100"])).line;
    expect(same).toMatchObject({ pct: "", load: "100" });
    expect(same).not.toHaveProperty("loads");
    expect(same).not.toHaveProperty("typing");
    const none = kept(line(["", ""])).line;
    expect(none?.load).toBe("");
    expect(none && stepsLoadSaid(none, words)).toBe("charge non notée");
    // 0 is a load, the weight of the body; a blank is none.
    expect(kept(line(["0", ""])).line).toMatchObject({ loads: ["0", ""] });
  });

  it("say which load is wrong", () => {
    expect(kept(line(["100", "1000", "120"]))).toEqual({ line: null, wrong: "load", set: 1 });
  });

  it("ask for the load of a %", () => {
    const typing = { ...forceTypingOf([]), by: "percent" as const };
    expect(kept(line(["", ""], { load: "", typing })).wrong).toBe("loadRequired");
    expect(kept(line(["", ""], { typing })).line).toMatchObject({ pct: "75", load: "90" });
  });
});

describe("A part timed by its rests", () => {
  it("lasts its rests and 45 s a set, whatever is done of it", () => {
    expect([partTextTitle(runWords, byMax), partTextHeading(runWords, byMax)]).toEqual([
      "Force ≈ 17′",
      "Force ≈ 17′ · repos 1:30",
    ]);
    expect(stepsTitleOf(stepsOf(byMax), words)).toBe("Force ≈ 17′ · repos 1:30");
    const { setRestSeconds: _, ...timed } = byMax;
    expect(partTextHeading(runWords, timed)).toBe("Force 16′30″");
  });

  it("has them between its sets in a run, and keeps them with the loads that were not noted", () => {
    const planned = session("2026-12-18", [byMax], { isPlanned: true });
    const [block] = runBlocks(planned, movements, 120, movementCatalogue);
    expect(block?.steps.filter((step) => step.betweenSets).map((step) => step.seconds)).toEqual(Array(7).fill(90));
    const steps = sessionRunSteps(planned, movements);
    const results = new Map(steps.slice(0, 3).map((step, at) => [at, newRunResult(1, step.loadKg)]));
    const now = "2026-12-18T18:00:00.000Z";
    const done = sessionRunFinish(
      planned,
      results,
      { on: "2026-12-18", at: "18:00:00" },
      now,
      [],
      new Map(),
      movements,
      newId,
    );
    expect(loadsOf(partOf(done))).toEqual([100, null, 120]);
    expect(partOf(done)).toMatchObject({ setRestSeconds: 90, capSeconds: 315 });
  });
});

it("a draft keeps the loads, the rest and what was being typed", () => {
  const part = stepsOf(byMax);
  const typing = { ...forceTypingOf(["100", "140", ""]), found: true };
  const typed = { at: { step: "series" as const, part: 0, block: 0, line: 0 }, line: { ...linesOf(part)[0], typing } };
  const entry = { ...newStepsEntry(false), parts: [part], at: typed.at, typed };
  const read = stepsEntryRead(JSON.stringify(entry), choices, catalogues.aliases);
  expect(read?.parts[0]).toMatchObject({ setRest: "90" });
  expect(read?.parts[0] && linesOf(read.parts[0])[0]?.loads).toEqual(linesOf(part)[0]?.loads);
  expect(read?.typed?.line).toMatchObject({ typing });
});
