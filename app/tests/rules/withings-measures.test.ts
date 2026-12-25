import { expect, it } from "vitest";
import { receivedWeighInGroup } from "../../src/rules/body-weight";
import { WITHINGS_MEASURES_TYPES, withingsMeasuresRead } from "../../src/rules/withings-measures";

const measures = [
  { value: 78_255, type: 1, unit: -3 },
  { value: 1523, type: 8, unit: -2 },
  { value: 598, type: 76, unit: -1 },
];
const group = { grpid: 1, date: 1_797_000_000, category: 1, measures };
const body = (more: object = {}) => ({
  updatetime: 1_797_100_000,
  timezone: "Europe/Paris",
  measuregrps: [group],
  ...more,
});
const read = (more?: object) => withingsMeasuresRead(body(more), "America/New_York");
const weighIns = (more?: object) =>
  receivedWeighInGroup(read(more)?.values ?? []).weighIns.map(({ at, weightKg, fatMassKg, muscleMassKg }) =>
    [at, weightKg, fatMassKg, muscleMassKg].map((value) => value?.toString() ?? null),
  );

it("reads a weigh-in to the hundredth, on the clock of the scale", () => {
  expect(WITHINGS_MEASURES_TYPES).toBe("1,8,76");
  // 78.255 is a little less in a double: 78.25, as the C# rounds it (received-weigh-ins).
  expect(weighIns()).toEqual([["2026-12-11T15:40:00+01:00", "78.25", "15.23", "59.8"]]);
  expect(read()).toMatchObject({ unread: 0, next: null, updatedAt: 1_797_100_000 });
});

it("writes any clock, and takes that of the phone when the answer names none", () => {
  const at = (timezone: unknown) => weighIns({ timezone })[0]?.[0];
  expect(at(undefined)).toBe("2026-12-11T09:40:00-05:00");
  expect(at("Mars/Olympus")).toBe("2026-12-11T09:40:00-05:00");
  expect(at("Asia/Kolkata")).toBe("2026-12-11T20:10:00+05:30");
  expect(at("America/St_Johns")).toBe("2026-12-11T11:10:00-03:30");
  expect(at("UTC")).toBe("2026-12-11T14:40:00+00:00");
});

it("a power of ten leaves no trace in the figures", () => {
  const kg = (value: unknown, unit: unknown) =>
    read({ measuregrps: [{ ...group, measures: [{ value, type: 1, unit }] }] })?.values[0]?.value;
  expect(kg(60_001, -3)).toBe(60.001); // and 60001 * 10 ** -3 is 60.001000000000005
  expect(kg(78, 0)).toBe(78);
  expect(kg(8, 1)).toBe(80);
  for (const [value, unit] of [
    ["78", 0],
    [78.5, 0],
    [78, "0"],
    [78, undefined],
    [78, 0.5],
    [null, 0],
  ])
    expect(kg(value, unit)).toBeUndefined();
});

it("leaves goals out, counts what cannot be read, and keeps the rest", () => {
  const page = read({
    measuregrps: [{ ...group, category: 2 }, null, { ...group, date: "soon" }, { ...group, measures: null }, group],
  });
  expect(page?.unread).toBe(3);
  expect(page?.values).toHaveLength(3);
  // Other measures, and a weigh-in without its weight, are nothing for the logbook.
  expect(weighIns({ measuregrps: [{ ...group, measures: [{ value: 21, type: 6, unit: 0 }] }] })).toEqual([]);
  expect(weighIns({ measuregrps: [{ ...group, measures: measures.slice(1) }] })).toEqual([]);
});

it("says where the next page starts", () => {
  expect(read({ more: 1, offset: 200 })?.next).toBe(200);
  expect(read({ more: true, offset: "200" })?.next).toBe(200);
  expect(read({ more: 0, offset: 0 })?.next).toBeNull();
  expect(read({ more: 1 })).toBeNull();
});

it("takes the time of the answer as a number or a text", () => {
  expect(read({ updatetime: "1797100000" })?.updatedAt).toBe(1_797_100_000);
  expect(read({ updatetime: undefined })?.updatedAt).toBeNull();
});

it("is nothing without a list of measures", () => {
  for (const other of [undefined, null, [], {}, { measuregrps: {} }])
    expect(withingsMeasuresRead(other, "Europe/Paris")).toBeNull();
});
