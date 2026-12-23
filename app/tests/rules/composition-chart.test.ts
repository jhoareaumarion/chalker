import { expect, it } from "vitest";
import { bodyWeightForget, bodyWeightReceive } from "../../src/rules/body-weight";
import { compositionOf } from "../../src/rules/composition-chart";
import { Decimal } from "../../src/rules/decimal";

// Not compared with the C#: Composition.cshtml.cs reads its database. The charts are (composition-drawings.test.ts).

const TODAY = "2026-12-22";

const now = new Date("2026-12-22T07:30:00Z");

const weighIn = (day: string, fat: string | null, muscle: string | null, time = "06:42:10") =>
  bodyWeightReceive(
    {
      at: `${day}T${time}+01:00`,
      weightKg: Decimal.of("74.5"),
      fatMassKg: fat === null ? null : Decimal.of(fat),
      muscleMassKg: muscle === null ? null : Decimal.of(muscle),
    },
    now,
    () => `${day} ${time}`,
  );

it("has nothing without a weigh-in that has a mass", () => {
  expect(compositionOf([], TODAY)).toBeNull();
  const forgotten = bodyWeightForget(weighIn("2026-12-20", "12", "59"), now);
  expect(compositionOf([weighIn("2026-12-21", null, null), forgotten], TODAY)).toBeNull();
});

it("reads the last 90 days, and draws each mass that has two values", () => {
  const all = [
    weighIn("2026-09-23", "14", "58"),
    weighIn("2026-09-24", "13", "58.5"),
    weighIn("2026-12-22", "12", null, "20:00:00"),
    weighIn("2026-12-22", "12.5", null),
  ];
  const composition = compositionOf(all, TODAY);
  expect(composition?.last.id).toBe("2026-12-22 20:00:00");
  expect(composition?.recent.map((w) => w.id)).toEqual([
    "2026-12-22 20:00:00",
    "2026-12-22 06:42:10",
    "2026-09-24 06:42:10",
  ]);
  expect(composition?.charts.map(({ mass, points }) => [mass, points.map((p) => [p.at, p.kg.toString()])])).toEqual([
    [
      "fat",
      [
        ["2026-09-24T06:42:10", "13"],
        ["2026-12-22T06:42:10", "12.5"],
        ["2026-12-22T20:00:00", "12"],
      ],
    ],
  ]);
});

it("keeps the latest one, however old, without a chart", () => {
  const composition = compositionOf([weighIn("2026-01-10", null, "59")], TODAY);
  expect(composition).toMatchObject({ last: { measuredOn: "2026-01-10" }, recent: [], charts: [] });
});

it("draws both masses on the scale of the one that changes most", () => {
  const all = [weighIn("2026-12-01", "12", "50"), weighIn("2026-12-20", "12.4", "57")];
  const charts = compositionOf(all, TODAY)?.charts ?? [];
  expect(charts.map(({ mass, chart }) => [mass, chart.ticks.length])).toEqual([
    ["fat", 5],
    ["muscle", 5],
  ]);
});
