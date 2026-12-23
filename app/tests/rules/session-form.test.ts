import { type BenchmarkLevel, benchmarkCatalogueFind, benchmarkVersion } from "../../src/rules/benchmark-catalogue";
import type { Decimal } from "../../src/rules/decimal";
import {
  type MovementChoice,
  type MovementChoices,
  movementChoicesFind,
  newMovementChoices,
} from "../../src/rules/movement-choices";
import type { SessionPart } from "../../src/rules/session";
import {
  type DefaultFor,
  newPartForm,
  PART_FORM_DEFAULT_CALORIES,
  PART_FORM_DEFAULT_REPS,
  PART_FORM_TYPES,
  type PartForm,
  partFormAddLine,
  partFormBlockAt,
  partFormCopyOf,
  partFormForBenchmark,
  partFormFrom,
  partFormMarkedBenchmark,
  partFormOffered,
  partFormOneQuantityPerLine,
  partFormReplace,
  partFormReset,
  partFormSetRounds,
  partFormShareUnits,
  partFormSpreadLastRound,
  partFormTileOf,
  partFormTimesValue,
  partFormToFields,
  partFormViewDefaultFor,
  partFormViewErrorFor,
  partFormViewFieldOf,
  partFormViewIsLoadedHold,
  partFormViewSum,
} from "../../src/rules/session-form";
import type { FormError, SessionError } from "../../src/rules/session-input";
import type { Sex } from "../../src/rules/sex";
import type { StandardKind } from "../../src/rules/standards";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movementCatalogue, movements } from "../comparison/made-up";

const choices = newMovementChoices(movements.values(), movementCatalogue);

type Defaults = Record<StandardKind, Decimal>;

type Change = { form: PartForm } & (
  | { rule: "addLine"; movement: string; reps: number[] | null; load: Decimal | null }
  | { rule: "oneQuantity"; defaults: Defaults }
  | { rule: "replace"; line: number; movement: string; defaults: Defaults }
  | {
      rule: "reset";
      line: number;
      movement: string;
      reps: string | null;
      load: { unit: string; value: string; pair: boolean } | null;
      defaults: Defaults;
    }
  | { rule: "shareUnits" }
  | { rule: "spread"; extraReps: number }
);

type Input =
  | { part: SessionPart }
  | { benchmark: string; level: BenchmarkLevel; loads: Sex; without?: string }
  | Change
  | { form: PartForm }
  | { code: SessionError }
  | { errors: FormError[]; asked: string[] }
  | Record<never, never>;

const checked = (form: PartForm) => ({
  fields: partFormToFields(form, choices),
  rounds: partFormSetRounds(form, choices),
  tiles: form.movements.map((_, i) => partFormTileOf(form, i, choices)),
  sum: partFormViewSum(form, choices),
  holds: form.movements.map((_, i) => [true, false].map((p) => partFormViewIsLoadedHold(form, i, choices, p))),
  blocks: form.movements.map((_, i) => partFormBlockAt(form, i)),
  times: partFormTimesValue(form),
});

const movement = (id: string): MovementChoice => {
  const found = movementChoicesFind(choices, id);
  if (!found) throw new Error(id);
  return found;
};

const from =
  (defaults: Defaults): DefaultFor =>
  (kind) =>
    defaults[kind];

function changed({ form, ...by }: Change): PartForm | null {
  switch (by.rule) {
    case "addLine":
      return partFormAddLine(form, movement(by.movement), by.reps, by.load);
    case "oneQuantity":
      return partFormOneQuantityPerLine(form, choices, from(by.defaults));
    case "replace":
      return partFormReplace(form, by.line, movement(by.movement), choices, from(by.defaults));
    case "reset":
      return partFormReset(form, by.line, movement(by.movement), by.reps, by.load, from(by.defaults));
    case "shareUnits":
      return partFormShareUnits(form);
    case "spread":
      return partFormSpreadLastRound(form, by.extraReps, choices);
  }
}

const without = (name: string | undefined): MovementChoices => ({
  ...choices,
  all: choices.all.filter((m) => m.name !== name),
});

const error = (code: SessionError, place: Partial<FormError>): FormError => ({
  part: 0,
  code,
  set: null,
  line: null,
  quantity: null,
  lift: null,
  block: null,
  ...place,
});

compare("session-forms", (input: Input) => {
  if ("part" in input) {
    const form = partFormFrom(input.part, movements);
    return { form, copy: partFormCopyOf(input.part, movements), checked: checked(form) };
  }
  if ("benchmark" in input) {
    const benchmark = benchmarkCatalogueFind(benchmarkCatalogue, input.benchmark);
    if (!benchmark) throw new Error(input.benchmark);
    const version = benchmarkVersion(benchmark, input.level);
    return { form: partFormForBenchmark(benchmark, version, input.loads, without(input.without)) };
  }
  if ("rule" in input) return { form: changed(input) };
  if ("form" in input) {
    return {
      checked: checked(input.form),
      marked: partFormMarkedBenchmark(input.form, benchmarkCatalogue)?.key ?? null,
    };
  }
  if ("errors" in input) return { found: input.asked.map((field) => partFormViewErrorFor(input.errors, field)) };
  if ("code" in input) {
    const places: Partial<FormError>[] = [
      {},
      { set: 1 },
      { line: 2 },
      { set: 1, line: 2 },
      { line: 2, quantity: 0 },
      { set: 1, line: 2, quantity: 1 },
      { lift: 0 },
      { lift: 1 },
      { block: 0 },
      { block: 2, lift: 1 },
    ];
    const errors = places.map((place) => error(input.code, place));
    return { fields: errors.map((e) => ({ error: e, field: partFormViewFieldOf(e) })) };
  }
  const kinds: StandardKind[] = ["box", "dumbbell", "kettlebell"];
  return {
    types: PART_FORM_TYPES,
    offered: partFormOffered("amrap"),
    offeredToARest: partFormOffered("rest"),
    offeredToNone: partFormOffered(null),
    start: newPartForm(),
    defaultReps: PART_FORM_DEFAULT_REPS,
    defaultCalories: PART_FORM_DEFAULT_CALORIES,
    defaults: kinds.map((kind) => ({ kind, value: partFormViewDefaultFor(kind) })),
  };
});
