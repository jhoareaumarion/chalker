import {
  type Benchmark,
  type BenchmarkCatalogue,
  type BenchmarkVersion,
  benchmarkCatalogueFind,
  benchmarkLoadFor,
} from "./benchmark-catalogue";
import { benchmarkCatalogueCode, benchmarkCatalogueLevelFromCode } from "./benchmark-catalogue-rules";
import { Decimal } from "./decimal";
import { frenchNumber } from "./french";
import { metresChoiceOf } from "./metres";
import type { Movements } from "./movement";
import {
  type MovementChoice,
  type MovementChoices,
  movementChoiceIsBell,
  movementChoiceLoadInKg,
  movementChoicesFind,
  movementChoiceTakesReps,
} from "./movement-choices";
import { type QuantityUnit, quantityCode, quantityFromCode, quantityParse } from "./quantity";
import { renfoPlannerIsHeldInEachHand, renfoPlannerIsLoadedHold } from "./renfo-planner";
import {
  type AmrapPart,
  type MaxUnit,
  PART_MOVEMENT_MAX_PER_PART,
  PART_MOVEMENT_MAX_REPS,
  PART_MOVEMENT_MAX_SETS,
  type PartLine,
  type PartMovement,
  type PartType,
  partMovementCount,
  partMovementOrderedQuantities,
  SESSION_PART_MAX_TIMES,
  type SessionPart,
  sessionPartLines,
  strengthPartLiftIds,
  strengthPartSetsOf,
} from "./session";
import {
  isBlank,
  type LineFields,
  type LineSetFields,
  newPartFields,
  type PartFields,
  type QuantityFields,
} from "./session-fields";
import {
  type FormError,
  type SessionError,
  sessionInputLineUnit,
  sessionInputRoundCounts,
  sessionInputRoundCountsOf,
  sessionInputSpread,
  sessionInputSumOfSets,
} from "./session-input";
import type { Sex } from "./sex";
import {
  STANDARDS_DEFAULT_BOX_CM,
  STANDARDS_DEFAULT_DUMBBELL_KG,
  STANDARDS_DEFAULT_KETTLEBELL_KG,
  type StandardKind,
  standardsFor,
  standardsValues,
} from "./standards";

// Pages/Sessions/SessionForm.cs: a part as the form of a session holds it, every value as typed, with a decimal comma.
// What only the page of the site needs is left out: what is open, what is picked, and the fields of older pages.

/** The quantity of a line's first set. A blank `unit` is no unit. */
export interface QuantityForm {
  /** The index of its line, from 0. */
  readonly line: number;
  readonly unit: string | null;
  readonly value: string | null;
  readonly pair: boolean;
  /** The value when the session was saved, which stays a choice when it is off the list. */
  readonly original: string | null;
  /** The first set of the line is a warm-up. */
  readonly warmup: boolean;
  /** The second quantity of a set of a Renfo: a time with its load, or a load with its time. */
  readonly extraUnit: string | null;
  readonly extraValue: string | null;
  readonly extraPair: boolean;
}

/** A set of a line after its first. */
export interface LineSetForm extends QuantityForm {
  readonly reps: string | null;
  /** The unit and the pair are chosen once for the line: the set takes those of the first. */
  readonly sharedUnit: boolean;
}

/** One set of a Force part. */
export interface SetForm {
  /** The index of its lift among those of the part. */
  readonly lift: number;
  readonly reps: string | null;
  readonly load: string | null;
  readonly warmup: boolean;
  readonly failed: boolean;
  readonly reserve: string | null;
  readonly percent: string | null;
  /** Its load may be blank, for one that is not noted (ADR 0078). */
  readonly loadOptional?: true;
}

/** How long a line lasts in an EMOM done in turn: "0:30", or whole minutes. */
export interface LineIntervalForm {
  readonly line: number;
  readonly value: string | null;
}

export interface PartForm {
  /** Null for a part whose type is not chosen yet. */
  readonly type: PartType | null;
  readonly description: string | null;
  readonly times: string | null;
  /** The rounds of a For Time of one block, in place of `times`. */
  readonly soleRounds: string | null;
  readonly firstPrSearch: boolean;
  readonly warmup: boolean;
  /** The text of the whiteboard the part was read from, and the type it was read as. */
  readonly sourceText: string | null;
  readonly sourceType: PartType | null;
  readonly benchmarkKey: string | null;
  readonly benchmarkVersion: string | null;
  readonly rest: string | null;
  readonly durationMin: string | null;
  readonly rounds: string | null;
  readonly extraReps: string | null;
  /** What was done of each line in the last round of an AMRAP. */
  readonly lastRound: readonly (string | null)[];
  /** A full round, one told movement by movement, or extra reps typed as one total; null when it is not said. */
  readonly lastRoundState: "full" | "partial" | "total" | null;
  readonly capMin: string | null;
  readonly outcome: "finished" | "capped" | null;
  readonly timeMin: string | null;
  readonly timeSec: string | null;
  readonly repsMissing: string | null;
  /** The reps done at the cap: a score saved so before ADR 0053. */
  readonly repsAtCap: string | null;
  readonly intervalSeconds: string | null;
  readonly intervalCount: string | null;
  readonly totalReps: string | null;
  /** The ids of the lifts of a Force part, one at least. */
  readonly lifts: readonly (string | null)[];
  readonly forceCapMin: string | null;
  /** The seconds between its sets, when it is timed by them rather than by `forceCapMin` (ADR 0078). */
  readonly forceSetRest?: string;
  readonly sets: readonly SetForm[];
  /** The ids of the movements of the lines, in order. */
  readonly movements: readonly string[];
  /** The indexes of the lines of the buy-in of an AMRAP, which come first. */
  readonly buyIn: readonly number[];
  readonly intervals: readonly LineIntervalForm[];
  /** The rounds of each block; empty without blocks. */
  readonly blockRounds: readonly (string | null)[];
  /** The block of each line. A line added since has none: it is in the last one. */
  readonly blockOf: readonly number[];
  /** The lines asked for as many as possible, and of what. */
  readonly maxes?: readonly { readonly line: number; readonly unit: MaxUnit }[];
  /** The reps of the first set of each line. */
  readonly reps: readonly (string | null)[];
  readonly qty: readonly QuantityForm[];
  readonly moreSets: readonly LineSetForm[];
  readonly note: string | null;
}

export const newQuantityForm = (line: number, more: Partial<QuantityForm> = {}): QuantityForm => ({
  line,
  unit: null,
  value: null,
  pair: false,
  original: null,
  warmup: false,
  extraUnit: null,
  extraValue: null,
  extraPair: false,
  ...more,
});

export const newLineSetForm = (line: number, more: Partial<LineSetForm> = {}): LineSetForm => ({
  ...newQuantityForm(line),
  reps: null,
  sharedUnit: false,
  ...more,
});

export const newSetForm = (more: Partial<SetForm> = {}): SetForm => ({
  lift: 0,
  reps: null,
  load: null,
  warmup: false,
  failed: false,
  reserve: null,
  percent: null,
  ...more,
});

/** What a new part starts with. */
export const newPartForm = (more: Partial<PartForm> = {}): PartForm => ({
  type: null,
  description: null,
  times: "1",
  soleRounds: null,
  firstPrSearch: false,
  warmup: false,
  sourceText: null,
  sourceType: null,
  benchmarkKey: null,
  benchmarkVersion: null,
  rest: null,
  durationMin: null,
  rounds: "0",
  extraReps: "0",
  lastRound: [],
  lastRoundState: null,
  capMin: null,
  outcome: "finished",
  timeMin: null,
  timeSec: null,
  repsMissing: null,
  repsAtCap: null,
  intervalSeconds: "60",
  intervalCount: null,
  totalReps: null,
  lifts: [null],
  forceCapMin: null,
  sets: [newSetForm()],
  movements: [],
  buyIn: [],
  intervals: [],
  blockRounds: [],
  blockOf: [],
  reps: [],
  qty: [],
  moreSets: [],
  note: null,
  ...more,
});

/** The types in the order of the choice, the scored ones first. */
export const PART_FORM_TYPES: readonly PartType[] = [
  "amrap",
  "for_time",
  "emom",
  "strength",
  "accessory",
  "free_form",
  "rest",
];

/** The types offered to a part: a rest is kept, and not offered to another part. */
export const partFormOffered = (chosen: PartType | null): readonly PartType[] =>
  PART_FORM_TYPES.filter((type) => type !== "rest" || chosen === "rest");

/** The reps a new line starts with. */
export const PART_FORM_DEFAULT_REPS = "10";

/** The value a new quantity in calories starts with. */
export const PART_FORM_DEFAULT_CALORIES = "10";

/** The value a new standard quantity starts with: the athlete's own, or the standard one (`partFormViewDefaultFor`). */
export type DefaultFor = (kind: StandardKind) => Decimal;

export const partFormViewDefaultFor: DefaultFor = (kind) =>
  ({
    box: STANDARDS_DEFAULT_BOX_CM,
    dumbbell: STANDARDS_DEFAULT_DUMBBELL_KG,
    kettlebell: STANDARDS_DEFAULT_KETTLEBELL_KG,
  })[kind];

/** The benchmark the part is an attempt of, while it is still of the type that benchmark has. */
export function partFormMarkedBenchmark(form: PartForm, catalogue: BenchmarkCatalogue): Benchmark | null {
  const benchmark = benchmarkCatalogueFind(catalogue, form.benchmarkKey);
  const marked = benchmarkCatalogueLevelFromCode(form.benchmarkVersion) !== null && benchmark?.type === form.type;
  return marked ? benchmark : null;
}

/** The times typed, when they are a whole number from 1 to 10. */
export function partFormTimesValue(form: PartForm): number | null {
  const times = /^[0-9]+$/.test(form.times ?? "") ? Number(form.times) : 0;
  return times >= 1 && times <= SESSION_PART_MAX_TIMES ? times : null;
}

/** The block of a line, from 0. */
export const partFormBlockAt = (form: PartForm, line: number) =>
  form.blockOf[line] ?? Math.max(0, form.blockRounds.length - 1);

export const partFormIntervalAt = (form: PartForm, line: number): LineIntervalForm | null =>
  form.intervals.find((i) => i.line === line) ?? null;

/** What a line counts in one round and its unit; 0 for a line that has nothing to tell in the last round. */
export function partFormTileOf(
  form: PartForm,
  index: number,
  choices: MovementChoices,
): { readonly count: number; readonly unit: QuantityUnit | null } {
  const movement = movementChoicesFind(choices, form.movements[index] ?? null);
  if (!movement) return { count: 0, unit: null };
  const count = roundCountsOf(form, choices).counts[index] ?? 0;
  return { count, unit: sessionInputLineUnit(lineOf(form, movement, index)) };
}

/** The rounds the lines make from their sets, or null when they are typed. */
export const partFormSetRounds = (form: PartForm, choices: MovementChoices) => roundCountsOf(form, choices).rounds;

/** The rounds, and what each line counts; 0 for a movement that is not among the choices. */
function roundCountsOf(form: PartForm, choices: MovementChoices) {
  const found = foundLines(form, choices);
  const { rounds, counts } = sessionInputRoundCounts(found.map(({ movement, index }) => lineOf(form, movement, index)));
  const byLine = new Map(found.map(({ index }, k) => [index, counts[k] ?? 0]));
  return { rounds, counts: form.movements.map((_, index) => byLine.get(index) ?? 0) };
}

const foundLines = (form: PartForm, choices: MovementChoices) =>
  form.movements.flatMap((id, index) => {
    const movement = movementChoicesFind(choices, id);
    return movement ? [{ movement, index }] : [];
  });

/** Spreads extra reps over the last round, line by line; when they do not fit in one round, it stays blank. */
export function partFormSpreadLastRound(form: PartForm, extraReps: number, choices: MovementChoices): PartForm {
  const aligned = partFormAlignReps(form);
  const { counts } = roundCountsOf(aligned, choices);
  const spread = sessionInputSpread(extraReps, counts);
  return { ...aligned, lastRound: counts.map((_, i) => (spread ? String(spread[i]) : null)) };
}

/**
 * Adds a line with the reps of each set and, on a movement loaded in kg, one load. What is not valid is left out. Null
 * when the part already has the most lines.
 */
export function partFormAddLine(
  form: PartForm,
  movement: MovementChoice,
  reps: readonly number[] | null,
  load: Decimal | null,
): PartForm | null {
  const line = form.movements.length;
  if (line >= PART_MOVEMENT_MAX_PER_PART) return null;
  const aligned = partFormAlignReps(form);
  const [first, ...others] = (reps ?? [])
    .filter((r) => r >= 1 && r <= PART_MOVEMENT_MAX_REPS)
    .slice(0, PART_MOVEMENT_MAX_SETS);
  const given = load && partFormNumber(load);
  const value = given && movementChoiceLoadInKg(movement) && !quantityParse(given, "kg").problem ? given : null;
  const quantity = { unit: value === null ? null : quantityCode("kg"), value };
  return {
    ...aligned,
    movements: [...form.movements, movement.id],
    reps: [...aligned.reps, movement.isRest || first === undefined ? null : String(first)],
    lastRound: [...aligned.lastRound, null],
    qty: value === null ? form.qty : [...form.qty, newQuantityForm(line, quantity)],
    moreSets: [...form.moreSets, ...others.map((r) => newLineSetForm(line, { reps: String(r), ...quantity }))],
  };
}

/** One set of a line: its reps, its quantity when the line has one, and whether it is a warm-up. */
export interface LineSet {
  readonly reps: string | null;
  readonly quantity: QuantityForm | null;
  readonly warmup: boolean;
}

/** The sets of a line, one at least. */
export function partFormLineSetsOf(form: PartForm, line: number): readonly [LineSet, ...LineSet[]] {
  const first = form.qty.find((q) => q.line === line) ?? null;
  return [
    { reps: form.reps[line] ?? null, quantity: first, warmup: first?.warmup === true },
    ...form.moreSets
      .filter((s) => s.line === line)
      .map(({ reps, sharedUnit: _, warmup, ...quantity }) => ({
        reps,
        quantity: first && { ...quantity, warmup: false },
        warmup,
      })),
  ];
}

/** `reps` and `lastRound` as long as `movements`. */
export const partFormAlignReps = (form: PartForm): PartForm => ({
  ...form,
  reps: form.movements.map((_, i) => form.reps[i] ?? null),
  lastRound: form.movements.map((_, i) => form.lastRound[i] ?? null),
});

/**
 * Gives every line one quantity: the first it has, or that of its movement. A line of an EMOM done in turn has a duration
 * instead, so its value is blank. A rest has no quantity, and a line that takes no reps has none.
 */
export function partFormOneQuantityPerLine(form: PartForm, choices: MovementChoices, defaultFor: DefaultFor): PartForm {
  const aligned = partFormAlignReps(form);
  const reps = [...aligned.reps];
  const qty: QuantityForm[] = [];
  let moreSets = aligned.moreSets;
  for (const { movement, index } of foundLines(form, choices)) {
    const change = (changed: (set: LineSetForm) => Partial<LineSetForm>) => {
      moreSets = moreSets.map((s) => (s.line === index ? { ...s, ...changed(s) } : s));
    };
    if (movement.isRest) {
      change(() => ({ unit: null, value: null, pair: false, original: null, warmup: false }));
      continue;
    }
    if (!movementChoiceTakesReps(movement)) {
      reps[index] = null;
      change(() => ({ reps: null }));
    }
    const first = form.qty.find((q) => q.line === index);
    if (first) {
      qty.push(first);
      continue;
    }
    const { unit, value } = defaultQuantity(movement, defaultFor);
    qty.push(newQuantityForm(index, { unit, value: partFormIntervalAt(form, index) ? "" : value }));
    change((s) => ({ unit: s.unit ?? unit }));
  }
  // A set of a line that is gone goes with it.
  const kept = moreSets.filter((s) => movementChoicesFind(choices, form.movements[s.line] ?? null));
  return { ...aligned, reps, qty, moreSets: kept.toSorted((a, b) => a.line - b.line) };
}

function defaultQuantity(movement: MovementChoice, defaultFor: DefaultFor) {
  const { defaultUnit } = movement;
  const kind = standardsFor(movement.implements, defaultUnit);
  const standard = kind && partFormNumber(defaultFor(kind));
  return {
    unit: defaultUnit && quantityCode(defaultUnit),
    value: defaultUnit === "cal" ? PART_FORM_DEFAULT_CALORIES : standard,
  };
}

const NO_EXTRA = { original: null, extraUnit: null, extraValue: null, extraPair: false };

/**
 * Puts another movement on a line. Its sets, reps, quantities and warm-ups stay; only what cannot carry over changes: a
 * rest has a duration instead of reps, a line that had no reps starts with the usual ones, and a line without a value takes
 * the unit and the value of the new movement.
 */
export function partFormReplace(
  form: PartForm,
  line: number,
  movement: MovementChoice,
  choices: MovementChoices,
  defaultFor: DefaultFor,
): PartForm {
  if (line < 0 || line >= form.movements.length) return form;
  const old = movementChoicesFind(choices, form.movements[line] ?? null);
  const isOwn = (q: QuantityForm) => q.line === line;

  let reps: { reps: string | null } | null = null;
  if (movement.isRest) {
    if (!old?.isRest) reps = { reps: null };
  } else if (movementChoiceTakesReps(movement) && !(old && movementChoiceTakesReps(old))) {
    reps = { reps: PART_FORM_DEFAULT_REPS };
  }

  const valueless = [...form.qty, ...form.moreSets].filter(isOwn).every((q) => isBlank(q.value));
  // A value off the list of the new movement stays offered.
  const changed: (q: QuantityForm) => Partial<QuantityForm> =
    movement.noUnit || valueless
      ? () => ({ ...defaultQuantity(movement, defaultFor), pair: false, ...NO_EXTRA })
      : (q) => ({ original: q.value });

  const aligned = partFormAlignReps(form);
  return {
    ...aligned,
    movements: form.movements.map((id, i) => (i === line ? movement.id : id)),
    reps: aligned.reps.map((r, i) => (i === line && reps ? reps.reps : r)),
    qty: form.qty.map((q) => (isOwn(q) ? { ...q, ...changed(q) } : q)),
    moreSets: form.moreSets.map((s) => (isOwn(s) ? { ...s, ...reps, ...changed(s) } : s)),
  };
}

/**
 * Sets a line to a movement with these reps, and with this quantity on every set or the one of the movement when `load` is
 * null. The number of sets, the warm-ups and the reps typed stay, unless the movement takes none.
 */
export function partFormReset(
  form: PartForm,
  line: number,
  movement: MovementChoice,
  reps: string | null,
  load: { readonly unit: string; readonly value: string; readonly pair: boolean } | null,
  defaultFor: DefaultFor,
): PartForm {
  const aligned = partFormAlignReps(form);
  const quantity =
    load && !movement.noUnit
      ? { unit: load.unit, value: load.value, pair: load.pair }
      : { ...defaultQuantity(movement, defaultFor), pair: false };
  const repsOf = (typed: string | null) => (reps === null ? null : (typed ?? reps));
  const warmup = form.qty.find((q) => q.line === line)?.warmup === true;
  return {
    ...aligned,
    movements: form.movements.map((id, i) => (i === line ? movement.id : id)),
    reps: aligned.reps.map((r, i) => (i === line ? repsOf(r) : r)),
    qty: [...form.qty.filter((q) => q.line !== line), newQuantityForm(line, { ...quantity, warmup })],
    moreSets: form.moreSets.map((s) =>
      s.line === line ? { ...s, ...quantity, ...NO_EXTRA, reps: repsOf(s.reps) } : s,
    ),
  };
}

/** Gives a set whose line chooses its unit and its pair once those of the first set. */
export const partFormShareUnits = (form: PartForm): PartForm => ({
  ...form,
  moreSets: form.moreSets.map((s) => {
    const first = s.sharedUnit ? form.qty.find((q) => q.line === s.line) : null;
    return first ? { ...s, unit: first.unit, pair: first.pair } : s;
  }),
});

/** A saved part to be done again: what it is made of, without its result, its photo nor its benchmark. */
export function partFormCopyOf(part: SessionPart, movements: Movements): PartForm {
  const { rounds, extraReps, outcome, timeMin, timeSec, repsMissing, repsAtCap, totalReps } = newPartForm();
  const form = partFormFrom(part, movements);
  // The reps of a set in max are what was done.
  const isMax = (line: number) => form.maxes?.some((max) => max.line === line) === true;
  return {
    ...form,
    reps: form.reps.map((reps, line) => (isMax(line) ? null : reps)),
    moreSets: form.moreSets.map((set) => (isMax(set.line) ? { ...set, reps: null } : set)),
    rounds,
    extraReps,
    outcome,
    timeMin,
    timeSec,
    repsMissing,
    repsAtCap,
    totalReps,
    lastRound: [],
    lastRoundState: null,
    sourceText: null,
    sourceType: null,
    benchmarkKey: null,
    benchmarkVersion: null,
  };
}

/**
 * A part as a version of a benchmark prescribes it, marked as an attempt, its result left to enter. A line whose movement
 * is not among the choices is left out.
 */
export function partFormForBenchmark(
  benchmark: Benchmark,
  version: BenchmarkVersion,
  loads: Sex,
  choices: MovementChoices,
): PartForm {
  const lines = version.lines.flatMap((line) => {
    const movement = choices.all.find((m) => m.name === line.movement);
    return movement ? [{ line, movement }] : [];
  });
  const quantities = lines.map(({ line }): Partial<QuantityForm> => {
    const [first] = line.quantities;
    const quantity = line.load ? { unit: "kg" as const, value: benchmarkLoadFor(line.load, loads) } : first;
    if (!quantity) return {};
    const value = partFormNumber(quantity.value);
    return { unit: quantityCode(quantity.unit), value, original: value };
  });
  const emom = benchmark.type === "emom";
  return newPartForm({
    type: benchmark.type,
    description: version.description,
    benchmarkKey: benchmark.key,
    benchmarkVersion: benchmarkCatalogueCode(version.level),
    durationMin: wholeMinutes(version.durationSeconds),
    capMin: wholeMinutes(version.timeCapSeconds),
    ...(emom ? { intervalSeconds: text(version.intervalSeconds), intervalCount: text(version.intervalCount) } : {}),
    movements: lines.map(({ movement }) => movement.id),
    reps: lines.map(({ line }) => text(line.reps[0] ?? null)),
    lastRound: lines.map(() => null),
    qty: quantities.flatMap((q, line) => (q.unit ? [newQuantityForm(line, q)] : [])),
    moreSets: lines.flatMap(({ line }, l) =>
      line.reps.slice(1).map((reps) => newLineSetForm(l, { ...quantities[l], reps: text(reps) })),
    ),
  });
}

/** A saved part as the form shows it to be corrected: every value as an athlete would type it. */
export function partFormFrom(part: SessionPart, movements: Movements): PartForm {
  const lines = sessionPartLines(part);
  // A set saved without a quantity shows the unit and the pair of the first set of its line that has one.
  const units = lines.map((sets) => sets.flatMap(partMovementOrderedQuantities)[0] ?? null);
  // A loaded hold planned without its load still asks for one, in kg.
  const holds = lines.flatMap(([{ movementId, maxUnit }], line) => {
    const name = movements.get(movementId)?.name ?? null;
    const asks =
      part.type === "accessory" && !part.isWarmup && !maxUnit && !units[line] && renfoPlannerIsLoadedHold(name);
    return asks ? [{ line, unit: quantityCode("kg"), pair: renfoPlannerIsHeldInEachHand(name) }] : [];
  });
  const maxes = lines.flatMap(([{ maxUnit }], line) => (maxUnit ? [{ line, unit: maxUnit }] : []));
  // The sets of a line that can have a second quantity: a time with its load, or metres with theirs.
  const paired = lines.map(
    ([{ movementId }]) => part.type === "accessory" || metresChoiceOf(movements.get(movementId)?.name) !== null,
  );
  const photo = part.sourceKind === "image";
  const amrap = part.type === "amrap" ? part : null;
  const forTime = part.type === "for_time" ? part : null;
  const emom = part.type === "emom" ? part : null;
  const force = part.type === "strength" ? part : null;
  const fresh = newPartForm();
  const time = forTime?.timeSeconds ?? null;
  return {
    ...fresh,
    type: part.type,
    description: part.description,
    times: String(part.times),
    warmup: part.isWarmup,
    firstPrSearch: force?.firstPrSearch === true,
    benchmarkKey: part.benchmarkKey,
    benchmarkVersion: part.benchmarkVersion && benchmarkCatalogueCode(part.benchmarkVersion),
    movements: lines.map(([first]) => first.movementId),
    buyIn: lines.flatMap(([first], line) => (first.isBuyIn ? [line] : [])),
    intervals: lines.flatMap(([first], line) =>
      first.intervalSeconds === null ? [] : [{ line, value: duration(first.intervalSeconds) }],
    ),
    blockRounds: part.blockRounds?.map(String) ?? [],
    blockOf: part.blockRounds ? lines.map(([first]) => first.block) : [],
    ...(maxes.length > 0 && { maxes }),
    reps: lines.map(([first]) => repsText(first)),
    qty: [
      ...lines.flatMap(([first], line) => firstQuantities(line, first, units[line] ?? null, paired[line] === true)),
      ...holds.map(({ line, ...asked }) => newQuantityForm(line, asked)),
    ],
    moreSets: lines.flatMap(([, ...others], line) =>
      others.map((set) => {
        const quantity = setQuantity(set, units[line] ?? null, paired[line] === true);
        return newLineSetForm(line, { ...quantity, ...holds.find((h) => h.line === line), reps: repsText(set) });
      }),
    ),
    ...(photo ? { sourceText: part.sourceText, sourceType: part.type } : {}),
    rest: part.type === "rest" ? duration(part.restSeconds) : null,
    ...(amrap ? scoreOf(amrap, lines) : {}),
    durationMin: wholeMinutes(amrap?.durationSeconds ?? null),
    capMin: wholeMinutes(forTime?.timeCapSeconds ?? null),
    outcome: forTime ? forTime.outcome : fresh.outcome,
    timeMin: wholeMinutes(time),
    timeSec: time === null ? null : String(time % 60).padStart(2, "0"),
    repsMissing: text(forTime?.repsMissing ?? null),
    repsAtCap: text(forTime?.repsAtCap ?? null),
    ...(emom ? { intervalSeconds: String(emom.intervalSeconds) } : {}),
    intervalCount: text(emom?.intervalCount ?? null),
    totalReps: text(emom?.totalReps ?? null),
    ...(force
      ? {
          lifts: strengthPartLiftIds(force),
          forceCapMin: wholeMinutes(force.capSeconds),
          ...(force.setRestSeconds !== undefined && { forceSetRest: String(force.setRestSeconds) }),
          note: force.note,
          sets: strengthPartLiftIds(force).flatMap((id, lift) =>
            strengthPartSetsOf(force, id).map((s) => ({
              lift,
              reps: String(s.reps),
              load: s.loadKg && partFormNumber(s.loadKg),
              ...(s.loadKg === null && { loadOptional: true as const }),
              warmup: s.isWarmup,
              failed: s.failed,
              reserve: text(s.repsInReserve),
              percent: text(s.prescribedPercent),
            })),
          ),
        }
      : {}),
  };
}

type Unit = { readonly unit: QuantityUnit; readonly pair: boolean };

/** All the quantities of a first set, trimmed to one later; a line that is `paired` has the second beside the first. */
function firstQuantities(line: number, set: PartMovement, unit: Unit | null, paired: boolean): QuantityForm[] {
  const warmup = set.isWarmup;
  const all = partMovementOrderedQuantities(set);
  if (all.length === 0 || paired) {
    // The mark of a warm-up is on the quantity, even when there is none.
    return unit || warmup ? [newQuantityForm(line, { ...setQuantity(set, unit, paired), warmup })] : [];
  }
  return all.map((q) => {
    const value = partFormNumber(q.value);
    return newQuantityForm(line, { unit: quantityCode(q.unit), pair: q.pair, value, original: value, warmup });
  });
}

function setQuantity(set: PartMovement, unit: Unit | null, paired: boolean): Partial<QuantityForm> {
  const [own, beside] = partMovementOrderedQuantities(set);
  const shown = own ?? unit;
  const value = own ? partFormNumber(own.value) : null;
  const extra = paired ? beside : undefined;
  return {
    unit: shown && quantityCode(shown.unit),
    pair: shown?.pair === true,
    value,
    original: value,
    warmup: set.isWarmup,
    extraUnit: extra ? quantityCode(extra.unit) : null,
    extraValue: extra ? partFormNumber(extra.value) : null,
    extraPair: extra?.pair === true,
  };
}

/**
 * The score of a saved AMRAP: its last round as saved, or a full one without extra reps, else one total. A part of a plan
 * has none to show.
 */
function scoreOf(part: AmrapPart, lines: readonly PartLine[]): Partial<PartForm> {
  if (part.rounds === null) return { rounds: null, extraReps: null };
  const extraReps = part.extraReps ?? 0;
  const score = { rounds: String(part.rounds), extraReps: String(extraReps) };
  const saved = part.lastRoundReps;
  if (saved) return { ...score, lastRound: lines.map((_, i) => text(saved[i] ?? null)), lastRoundState: "partial" };
  const { counts } = sessionInputRoundCountsOf(
    lines.map((sets) =>
      sets
        .filter((s) => s.restSeconds === null && !s.isBuyIn)
        .map((s) => partMovementCount(s.reps, s.quantities))
        .filter((c) => c > 0),
    ),
  );
  return counts.some((c) => c > 0) ? { ...score, lastRoundState: extraReps === 0 ? "full" : "total" } : score;
}

/** The reps of a set, or the duration of a set of a rest line. */
const repsText = (set: PartMovement) => (set.restSeconds === null ? text(set.reps) : duration(set.restSeconds));

/** `PartText.Duration`, as typed in a field: "1:30". */
const duration = (seconds: number) => `${Math.trunc(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;

/** Rounded down: 12:30, which could be saved once, shows as 12. */
const wholeMinutes = (seconds: number | null) => (seconds === null ? null : String(Math.trunc(seconds / 60)));

const text = (value: number | null) => (value === null ? null : String(value));

/** The values a standard quantity takes, with the one saved before when it is off the list; null when it is typed. */
export function partFormAllowed(movement: MovementChoice, quantity: QuantityForm): readonly Decimal[] | null {
  const kind = standardsFor(movement.implements, quantityFromCode(quantity.unit));
  if (!kind) return null;
  const values = standardsValues(kind);
  const kept = partFormParseNumber(quantity.original);
  return kept && !values.some((v) => v.equals(kept)) ? [...values, kept] : values;
}

/** A number as typed with a comma or a point, or null. */
export function partFormParseNumber(typed: string | null): Decimal | null {
  const match = /^([0-9]*)(?:\.([0-9]*))?$/.exec((typed ?? "").replaceAll(",", "."));
  const [whole = "", decimals = ""] = match?.slice(1) ?? [];
  return whole + decimals === "" ? null : Decimal.of(`${whole || "0"}${decimals && `.${decimals}`}`);
}

/** A quantity or a load as an athlete would type it: a decimal comma, two decimals at most. */
export const partFormNumber = (value: Decimal) => frenchNumber(value, "0.##");

/** The part to check with `sessionInputValidate`. A lift or a movement that is not among the choices counts as none. */
export function partFormToFields(form: PartForm, choices: MovementChoices): PartFields {
  const { type } = form;
  const lift = (id: string | null) => {
    const found = movementChoicesFind(choices, id);
    return found?.isLift ? found.id : null;
  };
  const sole = type === "for_time" && form.blockRounds.length === 0 && !isBlank(form.soleRounds);
  return newPartFields(type, {
    description: form.description,
    durationMinutes: form.durationMin,
    rounds: form.rounds,
    extraReps: form.extraReps,
    capMinutes: type === "strength" ? form.forceCapMin : form.capMin,
    outcome: form.outcome,
    timeMinutes: form.timeMin,
    timeSeconds: form.timeSec,
    repsAtCap: form.repsAtCap,
    intervalSeconds: form.intervalSeconds,
    intervalCount: form.intervalCount,
    lifts: (form.lifts.length === 0 ? [null] : form.lifts).map(lift),
    sets: form.sets.map(({ reserve, ...set }) => ({
      ...set,
      repsInReserve: /^[0-9]+$/.test(reserve ?? "") ? Number(reserve) : null,
    })),
    ...(form.forceSetRest !== undefined && { setRestSeconds: form.forceSetRest }),
    note: form.note,
    movements: foundLines(form, choices).map(({ movement, index }) => lineOf(form, movement, index)),
    times: form.times,
    warmup: form.warmup,
    sourceText: form.sourceType !== null && form.sourceType === type ? form.sourceText : null,
    totalReps: form.totalReps,
    fullRound: form.lastRoundState === "full" ? true : form.lastRoundState === "partial" ? false : null,
    firstPrSearch: form.firstPrSearch,
    benchmarkKey: form.benchmarkKey,
    benchmarkVersion: form.benchmarkVersion,
    totalRound: form.lastRoundState === "total",
    repsMissing: form.repsMissing,
    blockRounds: sole ? [form.soleRounds] : form.blockRounds,
    rest: form.rest,
  });
}

/** The sum of the sets of the lines: the result an EMOM starts with. */
export const partFormViewSum = (form: PartForm, choices: MovementChoices) =>
  sessionInputSumOfSets(partFormToFields(form, choices));

function lineOf(form: PartForm, movement: MovementChoice, index: number): LineFields {
  const hasReps = movementChoiceTakesReps(movement) || movement.isRest;
  const [first, ...others] = partFormLineSetsOf(form, index);
  const max = form.maxes?.find(({ line }) => line === index);
  const fields = (set: LineSet): LineSetFields => ({
    reps: hasReps ? set.reps : null,
    quantities: quantitiesOf(form, movement, set.quantity),
    warmup: set.warmup,
  });
  return {
    ...fields(first),
    movementId: movement.id,
    isRest: movement.isRest,
    moreSets: others.map(fields),
    lastRound: form.lastRound[index] ?? null,
    buyIn: form.type === "amrap" && form.buyIn.includes(index),
    interval: form.type === "emom" ? (partFormIntervalAt(form, index)?.value ?? null) : null,
    block: partFormBlockAt(form, index),
    ...(max && { maxUnit: max.unit }),
  };
}

/**
 * The quantities of a set: its own, then the one beside it, in a Renfo or for metres with a load. A blank value is no
 * quantity, whatever the unit. A movement without a unit takes none, except the time of a line of a Renfo with the load
 * beside it, and the metres of a handstand walk.
 */
function quantitiesOf(form: PartForm, movement: MovementChoice, q: QuantityForm | null): readonly QuantityFields[] {
  if (!q) return [];
  const renfo = form.type === "accessory";
  const bell = movementChoiceIsBell(movement);
  const second = quantityCode("second");
  const inTime = renfo && (q.unit === second || q.extraUnit === second);
  const metres = quantityCode("m");
  const carried = !renfo && metresChoiceOf(movement.name) !== null && (q.unit === metres || q.extraUnit === metres);
  const fields: QuantityFields[] = [];
  if ((!movement.noUnit || inTime || carried) && !isBlank(q.value)) {
    fields.push({ unit: q.unit, value: q.value, pair: q.pair && bell, allowed: partFormAllowed(movement, q) });
  }
  if ((renfo || carried) && !isBlank(q.extraValue) && !isBlank(q.extraUnit)) {
    const pair = q.extraPair && bell && q.extraUnit === quantityCode("kg");
    fields.push({ unit: q.extraUnit, value: q.extraValue, pair, allowed: null });
  }
  return fields;
}

/** A line of a planned Renfo that is a loaded hold: it asks for its load alone, in kg, and tells the time to hold. */
export function partFormViewIsLoadedHold(
  form: PartForm,
  line: number,
  choices: MovementChoices,
  planning: boolean,
): boolean {
  const name = movementChoicesFind(choices, form.movements[line] ?? null)?.name ?? null;
  return (
    planning &&
    !form.warmup &&
    form.type === "accessory" &&
    renfoPlannerIsLoadedHold(name) &&
    partFormLineSetsOf(form, line).every((s) => s.quantity?.unit === quantityCode("kg"))
  );
}

/** The field of its part an error points at, by the name the site gives it: "s2-load" for the load of the second set. */
export function partFormViewFieldOf(error: FormError): string {
  const { code, set, line, quantity, lift, block } = error;
  if (block !== null) return `b${block + 1}-rounds`;
  if (lift !== null) return lift === 0 ? "lift" : `lift${lift + 1}`;
  if (line === null) {
    if (set === null) return FIELDS[code] ?? "desc";
    return `s${set + 1}-${code === "setRepsInvalid" ? "reps" : code === "setPercentInvalid" ? "pct" : "load"}`;
  }
  const ofSet = `mv${line + 1}${set === null ? "" : `-s${set + 1}`}`;
  if (quantity !== null) {
    const isUnit = code === "quantityUnitRequired" || code === "quantityUnitRepeated";
    return `${ofSet}-q${quantity + 1}-${isUnit ? "unit" : "value"}`;
  }
  if (code === "movementSetCountInvalid") return `mv${line + 1}-addset`;
  if (code === "movementIntervalInvalid") return `mv${line + 1}-int`;
  if (code === "lastRoundInvalid" || code === "lastRoundOverCount") return `lr${line + 1}`;
  return `${ofSet}-reps`;
}

/** The first error of a field, among those of one part. */
export const partFormViewErrorFor = (errors: readonly FormError[], field: string): SessionError | null =>
  errors.find((e) => partFormViewFieldOf(e) === field)?.code ?? null;

/** The field of an error of a part as a whole; "desc" for any other. */
const FIELDS: Partial<Record<SessionError, string>> = {
  durationRequired: "dur-min",
  durationInvalid: "dur-min",
  durationOutOfRange: "dur-min",
  roundsInvalid: "rounds",
  scoreRequired: "rounds",
  scoreTooEarly: "rounds",
  extraRepsInvalid: "reps",
  lastRoundOverRound: "reps",
  capInvalid: "cap-min",
  capOutOfRange: "cap-min",
  cappedWithoutCap: "cap-min",
  capRequired: "fcap-min",
  forceCapInvalid: "fcap-min",
  forceCapOutOfRange: "fcap-min",
  outcomeRequired: "out-finished",
  outcomeTooEarly: "out-finished",
  timeRequired: "time-min",
  timeInvalid: "time-min",
  timeOutOfRange: "time-min",
  timeOverCap: "time-min",
  repsMissingRequired: "missing",
  repsMissingInvalid: "missing",
  repsAtCapInvalid: "capreps",
  intervalLengthRequired: "len",
  intervalLengthInvalid: "len",
  intervalCountRequired: "count",
  intervalCountInvalid: "count",
  resultRequired: "totalreps",
  totalRepsInvalid: "totalreps",
  resultTooEarly: "totalreps",
  typeRequired: "t-amrap",
  timesInvalid: "times",
  partRestInvalid: "rest",
  liftRequired: "lift",
  setCountInvalid: "addset",
  noteTooLong: "note",
  movementCountInvalid: "mv",
  minuteNotFilled: "mv",
  turnOverTotal: "mv",
  movementUnresolved: "unk",
};
