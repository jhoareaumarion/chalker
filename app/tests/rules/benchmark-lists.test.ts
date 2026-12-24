import { describe, expect, it } from "vitest";

import {
  benchmarkCanMark,
  benchmarkGroupsOf,
  benchmarkRowMatches,
  benchmarkStepsOf,
  benchmarkVersionsOf,
} from "../../src/rules/benchmark-pages";
import { benchmarkAttemptOf } from "../../src/rules/comparison-view";
import { newMovementChoices } from "../../src/rules/movement-choices";
import type { PartText } from "../../src/rules/part-text";
import { partFormToFields } from "../../src/rules/session-form";
import { sessionInputValidate } from "../../src/rules/session-input";
import { sessionCreate } from "../../src/rules/session-rules";
import { stepsPartForm } from "../../src/rules/steps-rules";
import benchmarks from "../../src/texts/benchmarks.fr.json";
import { partTexts, reader, skillsetName } from "../../src/texts/texts";
import {
  amrap,
  benchmarkCatalogue,
  forTime,
  line,
  movementCatalogue,
  movements,
  newId,
  session,
  skillCatalogue,
} from "../comparison/made-up";

const words = reader(benchmarks);
const text: PartText = {
  text: partTexts,
  skillsetName,
  warmupEnabled: true,
  skills: skillCatalogue,
  benchmarks: benchmarkCatalogue,
  movements: movementCatalogue,
};
const choices = newMovementChoices(movements.values(), movementCatalogue);
const fran = benchmarkCatalogue.byKey.get("fran") as NonNullable<ReturnType<typeof benchmarkCatalogue.byKey.get>>;

const attempt = (on: string, timeSeconds: number, version: "rx" | "scaled") =>
  session(on, [
    forTime(720, [line("Thruster", [21]), line("Pull-up", [21])], {
      outcome: "finished",
      timeSeconds,
      benchmarkKey: "fran",
      benchmarkVersion: version,
    }),
  ]);

// Given latest first, as the data is read.
const attempts = benchmarkAttemptOf([
  attempt("2026-12-10", 300, "scaled"),
  attempt("2026-12-03", 290, "rx"),
  attempt("2026-11-05", 271, "rx"),
]);

describe("the catalogue of the benchmarks", () => {
  const groups = benchmarkGroupsOf(benchmarkCatalogue, attempts, movements, text, words);
  const rows = groups.flatMap((group) => group.rows);

  it("groups them by type, For Time first", () => {
    expect(groups.map((group) => group.type)).toEqual(["for_time", "amrap", "emom"]);
    expect(rows).toHaveLength(benchmarkCatalogue.all.length);
  });

  it("says the latest result of each, with its version", () => {
    expect(rows.find((row) => row.key === "fran")?.latest).toBe("5:00 · Scaled");
    expect(rows.find((row) => row.key === "grace")?.latest).toBeNull();
  });

  it("filters by the name and the movements, hyphens, case and spaces ignored", () => {
    const kept = (typed: string) => rows.filter((row) => benchmarkRowMatches(row, typed)).map((row) => row.key);
    expect(kept("  ")).toHaveLength(rows.length);
    expect(kept("pullup")).toContain("fran");
    expect(kept("FRAN")).toEqual(["fran"]);
    expect(kept("zzz")).toEqual([]);
  });
});

describe("the versions of a benchmark", () => {
  const of = (asked: string | null, done = attempts) =>
    benchmarkVersionsOf(fran, asked, done, movements, text, words);

  it("says the best of each version, and none of one never done", () => {
    expect(of(null).cards.map((card) => card.best)).toEqual([
      { score: "4:31", date: "5 nov." },
      { score: "5:00", date: "10 déc." },
      null,
    ]);
    expect(of(null).meta).toBe("cap 12 min");
  });

  it("checks the version asked for, else the last one done, else Rx", () => {
    expect(of("beginner").selected).toBe("beginner");
    expect(of("nothing").selected).toBe("scaled");
    expect(of(null, []).selected).toBe("rx");
  });
});

describe("a benchmark started and done twice", () => {
  // #1079 reported that the site would keep the count of a For Time as rounds, and so lose the attempt. It does not: the
  // count stays, and the part is a modified attempt.
  it("keeps its count and stays an attempt", () => {
    const [started] =
      benchmarkStepsOf(
        fran,
        "rx",
        "men",
        choices,
        {
          movement: (id) => choices.all.find((m) => m.id === id) ?? null,
          figure: (name) => name,
          max: () => ({ max: "", estimated: false }),
          attempt: () => "Fran · Rx",
        },
        benchmarkCatalogue,
        "2026-12-24T11:00:00.000Z",
        "2026-12-24T12:00:00",
        newId,
      ) ?? [];
    if (!started) throw new Error("Fran was not started");
    const fields = partFormToFields(stepsPartForm({ ...started, times: "2" }, true), choices);
    const { value } = sessionInputValidate(
      "2026-12-25T12:00",
      null,
      [fields],
      "2026-12-24T12:00:00",
      true,
      true,
      benchmarkCatalogue,
      newId,
    );
    if (!value) throw new Error("refused");
    const [part] = sessionCreate(value, "2026-12-24T11:00:00.000Z", newId).parts;
    expect(part).toMatchObject({ times: 2, blockRounds: null, benchmarkKey: "fran", benchmarkVersion: "rx" });
  });
});

describe("a part that can be marked", () => {
  it("is an AMRAP without a buy-in or a For Time without blocks", () => {
    const [plain] = session("2026-12-01", [amrap(600, [line("Burpee", [5])])]).parts;
    const [blocks] = session("2026-12-01", [forTime(600, [line("Burpee", [5])], { blockRounds: [3] })]).parts;
    expect(plain && benchmarkCanMark(plain)).toBe(true);
    expect(blocks && benchmarkCanMark(blocks)).toBe(false);
  });
});
