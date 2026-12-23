import { describe, expect, it } from "vitest";
import {
  type BodyWeight,
  type BodyWeightInputValid,
  bodyWeightDeleted,
  bodyWeightReceive,
  bodyWeightTyped,
} from "../../src/rules/body-weight";
import type { Day } from "../../src/rules/days";
import { Decimal } from "../../src/rules/decimal";
import { weightDelete, weightFormLast, weightFormSave } from "../../src/rules/weights";

// Not compared with the C#: WeightFormModel.cs and the pages beside it read and write their database. The order of the
// list is (weight-lists.test.ts).

const now = { instant: new Date("2026-12-22T07:30:15Z"), day: "2026-12-22", time: "08:30:15" };

const input = (kg: string, measuredOn: Day): BodyWeightInputValid => ({ weightKg: Decimal.of(kg), measuredOn });

const typed = (id: string, kg: string, day: Day): BodyWeight => bodyWeightTyped(input(kg, day), now, () => id);

const received = (id: string, kg: string, at: string): BodyWeight =>
  bodyWeightReceive({ at, weightKg: Decimal.of(kg), fatMassKg: null, muscleMassKg: null }, now.instant, () => id);

describe("saving a typed weight", () => {
  const save = (weights: BodyWeight[], corrected: BodyWeight | null, kg: string, day: Day) => {
    const { saved, removed, replacedKg } = weightFormSave(weights, corrected, input(kg, day), now, () => "new");
    return [saved.id, saved.weightKg?.toString(), saved.measuredOn, removed, replacedKg?.toString() ?? null];
  };
  const [monday, tuesday] = [typed("monday", "74.5", "2026-12-21"), typed("tuesday", "75", "2026-12-22")];

  it("adds one to a day without any", () => {
    expect(save([monday], null, "76", "2026-12-22")).toEqual(["new", "76", "2026-12-22", null, null]);
  });

  it("changes the one of the day, and says which weight it replaced when it is another", () => {
    expect(save([monday, tuesday], null, "76", "2026-12-22")).toEqual(["tuesday", "76", "2026-12-22", null, "75"]);
    expect(save([monday, tuesday], null, "75.0", "2026-12-22")).toEqual(["tuesday", "75", "2026-12-22", null, null]);
  });

  it("corrects one, on its day or on a free one", () => {
    expect(save([monday, tuesday], monday, "76", "2026-12-21")).toEqual(["monday", "76", "2026-12-21", null, null]);
    expect(save([monday, tuesday], monday, "76", "2026-12-20")).toEqual(["monday", "76", "2026-12-20", null, null]);
  });

  it("removes the one corrected when it moves to a day that has one", () => {
    expect(save([monday, tuesday], monday, "76", "2026-12-22")).toEqual([
      "tuesday",
      "76",
      "2026-12-22",
      "monday",
      "75",
    ]);
  });

  it("leaves the received ones of the day beside it", () => {
    const scale = received("scale", "74.52", "2026-12-22T06:42:10+01:00");
    expect(save([scale], null, "76", "2026-12-22")).toEqual(["new", "76", "2026-12-22", null, null]);
  });
});

it("proposes the last typed weight, never a received one", () => {
  const all = [
    typed("old", "74.5", "2026-12-20"),
    typed("last", "75", "2026-12-21"),
    received("scale", "74.52", "2026-12-22T06:42:10+01:00"),
  ];
  expect(weightFormLast(all)?.toString()).toBe("75");
  expect(weightFormLast(all.slice(2))).toBeNull();
});

it("deletes a typed weight, and keeps a received one without its values", () => {
  expect(weightDelete(typed("a", "75", "2026-12-21"), now.instant)).toBeNull();
  const left = weightDelete(received("b", "74.52", "2026-12-22T06:42:10+01:00"), now.instant);
  expect(left?.id).toBe("b");
  expect(left && bodyWeightDeleted(left)).toBe(true);
});
