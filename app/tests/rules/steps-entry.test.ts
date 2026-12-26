import { describe, expect, it } from "vitest";
import { catalogues } from "../../src/catalogues";
import { newMovementChoices } from "../../src/rules/movement-choices";
import type { StepsPart } from "../../src/rules/session-steps";
import { stepsEntryRead } from "../../src/rules/steps-draft";
import {
  newStepsEntry,
  newStepsFilledEntry,
  newStepsSummaryEntry,
  type StepsEntry,
  type StepsPlace,
  stepsAfterType,
  stepsArrive,
  stepsBefore,
  stepsEntryIsSame,
  stepsEntryIsStarted,
  stepsForClass,
  stepsNext,
  stepsRefusedAt,
  stepsWithBlockAdded,
  stepsWithType,
} from "../../src/rules/steps-flow";
import { stepsFinds, stepsGroupsOf, stepsNewName, stepsSearchKeysOf } from "../../src/rules/steps-moves";
import {
  newStepsBlock,
  newStepsFreeRenfo,
  newStepsLine,
  newStepsPart,
  newStepsSets,
  stepsWithWay,
} from "../../src/rules/steps-rules";
import { movements } from "../comparison/made-up";

// The order of the pages, the draft and the search: only the site's steps.js has them, so no case of the C# can show
// them. What the pages show and save is in tests/screens/entry.test.tsx and new-session.test.ts.

const choices = newMovementChoices(movements.values(), catalogues.movements);
const named = (name: string) => {
  const found = choices.all.find((m) => m.name === name);
  if (!found) throw new Error(`${name} is not in the catalogue`);
  return found;
};
const line = (part: StepsPart, name: string) => newStepsLine(part, named(name), "", "");
const amrap = () => {
  const part = newStepsPart("amrap");
  return { ...part, lines: [line(part, "Burpee")] };
};
const entryAt = (parts: StepsPart[], at: StepsPlace): StepsEntry => ({ ...newStepsEntry(false), parts, at });
const read = (entry: unknown) => stepsEntryRead(JSON.stringify(entry), choices, catalogues.aliases);

describe("the order of the pages", () => {
  /** The pages that « Continuer » leads through. */
  const walk = (entry: StepsEntry, ahead: boolean) => {
    const steps: string[] = [entry.at.step];
    for (let now = entry; now.at.step !== "summary"; ) {
      const to = stepsNext(now, ahead);
      if (!to) break;
      now = stepsArrive(now, to);
      steps.push(now.at.step);
    }
    return steps;
  };

  it("of an AMRAP, with a score when it was done", () => {
    const start = entryAt([amrap()], { step: "time", part: 0 });
    expect(walk(start, false)).toEqual(["time", "round", "parts", "end", "rpe", "summary"]);
    expect(walk(start, true)).toEqual(["time", "round", "parts", "end", "summary"]);
  });

  it("of an entry opened with its parts, which begins at its end and leaves from there", () => {
    const start = newStepsFilledEntry([amrap()], "Benchmark · Fran · Rx");
    expect(walk(start, false)).toEqual(["end", "rpe", "summary"]);
    expect(stepsBefore(start, false)).toBeNull();
  });

  it("for a class booked in Peppy, whose date is not asked", () => {
    const booked = { name: "WOD", day: "2026-12-31", startsAt: "18:30:00", endsAt: "19:30:00" };
    const own = (parts = [amrap()], ahead = true) =>
      stepsForClass(entryAt(parts, { step: "time", part: 0 }), booked, ahead);
    expect(own().date).toBe("2026-12-31T18:30");
    expect(walk(own(), true)).toEqual(["time", "round", "parts", "summary"]);
    // Done, its score is still to give.
    expect(walk(own(), false)).toEqual(["time", "round", "parts", "end", "rpe", "summary"]);
    expect(stepsBefore({ ...own(), at: { step: "summary", part: 0 } }, true)?.step).toBe("parts");

    // A benchmark begins on what is left to ask, and back leaves it.
    const benchmark = (ahead: boolean) =>
      stepsForClass(newStepsFilledEntry([amrap()], "Benchmark · Fran · Rx"), booked, ahead);
    expect(benchmark(true).at.step).toBe("summary");
    expect(stepsBefore(benchmark(true), true)).toBeNull();
    expect(benchmark(false).at.step).toBe("end");

    // Its draft is for this class alone.
    const draft = read(own()) as StepsEntry;
    expect(draft.booked).toEqual(booked);
    expect(stepsEntryIsSame(draft, own())).toBe(true);
    expect(stepsEntryIsSame(draft, stepsForClass(own(), { ...booked, day: "2027-01-01" }, true))).toBe(false);
    expect(stepsEntryIsSame(draft, newStepsEntry(false))).toBe(false);
  });

  // `finish` and `before` of steps-edit.js.
  const again = (parts = [amrap()]) =>
    newStepsSummaryEntry(parts, "Refaire une séance", { origin: "a", said: "Copie", date: null });

  it("of an entry that opens on its summary, which asks the score and the RPE once, unless it is to come", () => {
    const start = again();
    expect(stepsBefore(start, false)).toBeNull();
    const end = stepsArrive(start, { step: "end", part: 0, from: "summary" });
    expect(walk(end, true)).toEqual(["end", "summary"]);
    expect(walk(end, false)).toEqual(["end", "rpe", "summary"]);
    expect(walk({ ...end, asked: true }, false)).toEqual(["end", "summary"]);
    expect(stepsBefore(end, false)?.step).toBe("summary");
  });

  it("a part added from the summary leads back to it, and is not kept when it is left empty", () => {
    const type = stepsArrive(again(), { step: "type", part: 1, from: "summary" });
    const chosen = stepsWithType(type, 1, "emom");
    expect(stepsAfterType(chosen, 1)).toMatchObject({ step: "time", from: "summary" });
    expect(stepsBefore(chosen, false)?.step).toBe("summary");
    expect(stepsArrive(chosen, { step: "summary", part: 0 })).toMatchObject({
      parts: [{ type: "amrap" }],
      at: { step: "summary" },
    });
  });

  it("a draft goes on with the copy of the same session only", () => {
    const other = newStepsSummaryEntry([amrap()], "Refaire une séance", { origin: "b", said: "Copie", date: null });
    const draft = read({ ...again(), asked: true }) as StepsEntry;
    expect(draft).toMatchObject({ origin: "a", said: "Copie", onSummary: true, asked: true });
    expect([stepsEntryIsSame(draft, again()), stepsEntryIsSame(draft, other)]).toEqual([true, false]);
  });

  it("a part corrected from the summary leads back to it", () => {
    const at: StepsPlace = { step: "round", part: 0, from: "summary" };
    expect(stepsNext(entryAt([amrap()], at), false)?.step).toBe("summary");
  });

  it("a page that asks of a part that is gone gives the type of the next one", () => {
    expect(stepsArrive(entryAt([], { step: "type", part: 0 }), { step: "end", part: 0 }).at.step).toBe("type");
  });

  it("a type chosen, then left, keeps nothing once another page is reached", () => {
    const chosen = stepsWithType(entryAt([amrap()], { step: "type", part: 1 }), 1, "emom");
    expect(chosen.parts).toHaveLength(2);
    expect(stepsArrive(chosen, { step: "parts", part: 0 }).parts.map(({ type }) => type)).toEqual(["amrap"]);
  });

  it("an empty block is asked for again rather than doubled, and is not kept at the end", () => {
    const start = newStepsPart("for_time");
    const filled = { ...start, blocks: [{ ...newStepsBlock(), lines: [line(start, "Burpee")] }] };
    const once = stepsWithBlockAdded(filled, newStepsBlock());
    expect(stepsWithBlockAdded(once.part, newStepsBlock())).toEqual({ part: once.part, block: 1 });
    const at = { step: "round", part: 0, block: 1 } as const;
    const end = stepsArrive(entryAt([once.part], at), { step: "parts", part: 0 });
    expect(end.at.step).toBe("parts");
    expect(end.parts[0]?.blocks).toHaveLength(1);
  });

  it("a refused field is on the page that asks it", () => {
    const entry = entryAt([amrap()], { step: "summary", part: 0 });
    expect(stepsRefusedAt(entry, null, "date").at.step).toBe("end");
    expect(stepsRefusedAt(entry, null, "notes").at.step).toBe("summary");
  });
});

describe("a draft taken up again", () => {
  it("is the entry that was left, on its page, with the number being typed", () => {
    const part = amrap();
    const typing = { ...line(part, "Wall ball"), n: "37" };
    for (const at of [
      { step: "figures", part: 0, movement: named("Wall ball").id },
      // A line being corrected.
      { step: "figures", part: 0, line: 0 },
    ] satisfies StepsPlace[]) {
      const entry = { ...entryAt([part], at), notes: "Au parc", rpe: 7, typed: { at, line: typing } };
      expect(JSON.parse(JSON.stringify(read(entry)))).toEqual(JSON.parse(JSON.stringify(entry)));
    }
  });

  it("keeps the sets of a Renfo as they are, those not saved yet and those that a change of its way left out", () => {
    const renfo = newStepsFreeRenfo();
    const sets = newStepsSets(renfo, named("Back squat"), "", "");
    const differ = sets.rows?.map((row, i) => ({ ...row, v: ["5", `${50 + i}`] })) ?? null;
    const part = { ...renfo, blocks: [{ ...newStepsBlock(), lines: [{ ...sets, rows: differ }] }] };
    const entry = read(entryAt([stepsWithWay(part, false)], { step: "round", part: 0 }));
    expect(entry?.parts[0]?.blocks[0]).toMatchObject({ rounds: "3", lines: [{ n: "5", value: "50", rows: null }] });
    const [again] = entry?.parts ?? [];
    expect(again && stepsWithWay(again, true).blocks).toEqual(part.blocks);
  });

  it("gives a movement that is gone the one of its name, or a new one", () => {
    const part = amrap();
    const [burpee] = part.lines;
    const gone = { ...part, lines: ["Burpee", "Sandbag carry"].map((name) => ({ ...burpee, id: "gone", name })) };
    const entry = read(entryAt([gone as StepsPart], { step: "round", part: 0 }));
    expect(entry?.parts[0]?.lines.map(({ id }) => id)).toEqual([named("Burpee").id, "new:Sandbag carry"]);
  });

  it("is dropped, or keeps what still reads well, but never fails", () => {
    for (const content of ["", "{", "null", "[]", "3", "{}", '{"parts":3,"at":{}}']) {
      expect(stepsEntryRead(content, choices, catalogues.aliases)).toBeNull();
    }
    const lines = [{ n: 3, rows: [{}], cols: ["kg"] }];
    const entry = read({
      parts: [null, 3, { type: "unknown" }, { type: "amrap", duration: 12, lines, score: 1 }],
      at: { step: "elsewhere", part: -1 },
      date: 3,
      notes: null,
      rpe: 40,
      typed: { at: {}, line: { value: 52 } },
    });
    expect(entry?.parts.map(({ type, duration }) => [type, duration])).toEqual([["amrap", "12"]]);
    expect(entry?.parts[0]?.lines[0]).toMatchObject({ n: "10", rows: [{ v: [""], was: [], pair: false }] });
    expect(entry).toMatchObject({ at: { step: "type" }, date: null, notes: "", rpe: null });
  });

  it("is not kept while nothing was chosen", () => {
    expect(stepsEntryIsStarted(newStepsEntry(false))).toBe(false);
    expect(stepsEntryIsStarted(stepsWithType(newStepsEntry(false), 0, "amrap"))).toBe(true);
    expect(stepsEntryIsStarted(newStepsEntry(true))).toBe(false);
  });
});

describe("the choice of a movement", () => {
  const keys = stepsSearchKeysOf(choices, catalogues.aliases);
  const found = (asked: string) =>
    choices.all.filter(({ id }) => stepsFinds(asked)(keys.get(id) ?? "")).map((m) => m.name);

  it("finds by its words in any order, without accents, and by another name", () => {
    expect(found("swing american")).toEqual(["American kettlebell swing"]);
    expect(found("tractión")).toContain("Pull-up");
    expect(found("zzz")).toEqual([]);
    expect(found(" ")).toHaveLength(choices.all.length);
  });

  it("finds each movement that an ambiguous name stands for", () => {
    const [key, several] = [...catalogues.aliases.ambiguous].map(([k, a]) => [k, a.movements] as const)[0] ?? ["", []];
    expect(several.length).toBeGreaterThan(1);
    expect(found(key)).toEqual(expect.arrayContaining([...several]));
  });

  it("offers no rest", () => {
    const groups = stepsGroupsOf(choices);
    expect(groups.map(({ group }) => group).slice(0, 3)).toEqual(["gymnastics", "weights", "cardio"]);
    expect(groups.flatMap((g) => g.movements).some((m) => m.isRest)).toBe(false);
  });

  it("names a new movement with a capital, within the lengths of a name", () => {
    expect(stepsNewName("  sandbag carry ")).toBe("Sandbag carry");
    expect(stepsNewName("a")).toBeNull();
    expect(stepsNewName("a".repeat(200))).toBeNull();
  });
});
