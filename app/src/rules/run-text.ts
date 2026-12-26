import { barbellPlatesMakes, barbellPlatesSide, barbellPlatesUsed } from "./barbell-plates";
import type { Decimal } from "./decimal";
import { frenchNumber } from "./french";
import { type Movements, movementKeyOf } from "./movement";
import { movementTilesOf } from "./movement-tiles";
import {
  partTextBenchmarkOf,
  partTextDuration,
  partTextHeadings,
  partTextMax,
  partTextPerSide,
  partTextTimes,
  partTextTitle,
  partTextType,
} from "./part-text";
import { quantityCode } from "./quantity";
import { type RunAdjustment, type RunBlock, runBarbellLoads, runLadder, type WodPart } from "./run-model";
import type { RunWord, RunWords } from "./run-words";
import { amrapPartMaxUnit, type EmomPart, emomPartInTurn, emomPartTotalSeconds } from "./session";
import { type AdjustedValue, SESSION_ADJUSTMENT_RECOVERY_MINUTES } from "./session-adjustment";
import type { Equipment } from "./session-equipment";
import { type RunStep, sessionRunIsWod } from "./session-run";
import { sessionRunIsMaxSet } from "./session-run-rules";

// Pages/Sessions/Run.cshtml: the texts that the page of a run writes itself. Those of the step being done are in
// run-screen.ts, those of the summary in run-recap.ts.

/** A weight or a height, "82,5". */
export const runNumber = (value: Decimal) => frenchNumber(value, "0.##");

/** A length as a run says it: "14 min", "1 min 30 s", "30 s". */
export function runLength({ run }: RunWords, seconds: number): string {
  const [min, sec] = [String(Math.trunc(seconds / 60)), String(seconds % 60)];
  if (seconds < 60) return run("Run.Wod.Sec", sec);
  return sec === "0" ? run("Run.Wod.Min", min) : run("Run.Wod.MinSec", min, sec);
}

/** The name of a part: "AMRAP A", the warm-up, or the active recovery that replaced the plan. */
export function runPartName(
  words: RunWords,
  { part, letter }: Pick<RunBlock, "part" | "letter">,
  adjustment: RunAdjustment | null,
): string {
  if (adjustment === "recover" && part.type === "free_form") {
    return words.run("Prep.Recovery.Title", String(SESSION_ADJUSTMENT_RECOVERY_MINUTES));
  }
  return letter === null ? words.run("Run.Warmup") : `${partTextType(words, part)} ${letter}`;
}

/** What an adjustment changed: Back squat, "100" then "75 kg"; or "5 rounds" then "3". */
export function runChange(
  words: RunWords,
  { part, movementId, what, from, to }: AdjustedValue,
  movements: Movements,
): { readonly name: string | null; readonly from: string; readonly to: string } {
  const name = movements.get(movementId ?? "")?.name ?? null;
  const [before, after] = [runNumber(from), runNumber(to)];
  switch (what) {
    case "load":
      return { name, from: before, to: `${after} kg` };
    case "reps":
      return { name, from: before, to: after };
    case "rounds":
      return { name, from: words.run("Prep.Change.Rounds", before), to: after };
    case "intervals":
      return { name, from: words.run("Prep.Change.Intervals", before), to: after };
    case "duration":
      return {
        name: part.type === "for_time" ? words.run("Prep.Change.Cap") : null,
        from: runLength(words, from.toInteger()),
        to: runLength(words, to.toInteger()),
      };
  }
}

// --- A WOD ---

/** "AMRAP 14 min", "For Time · cap 12 min", "EMOM 10 × 1 min"; a benchmark by its name and version. */
export function runWodName(words: RunWords, part: WodPart): string {
  if (partTextBenchmarkOf(words, part)) return partTextTitle(words, part);
  const times = partTextTimes(part);
  if (part.type === "amrap") return `${times}${words.text("Type.Amrap")} ${runLength(words, part.durationSeconds)}`;
  if (part.type === "emom") return `${times}${words.text("Type.Emom")} ${emomLength(words, part)}`;
  const cap = part.timeCapSeconds;
  return times + (cap === null ? words.text("Type.ForTime") : words.text("Tag.ForTimeCap", runLength(words, cap)));
}

const emomLength = (words: RunWords, part: EmomPart) =>
  emomPartInTurn(part)
    ? runLength(words, emomPartTotalSeconds(part))
    : words.run("Run.Wod.Intervals", String(part.intervalCount), runLength(words, part.intervalSeconds));

/** What a WOD asks for: « Le plus de tours possible ». */
export function runWodTarget(words: RunWords, part: WodPart): string {
  if (part.type === "for_time") return words.run("Run.Wod.ForTime");
  if (part.type === "amrap") {
    const max = amrapPartMaxUnit(part);
    return words.run(max === null ? "Run.Wod.Amrap" : max === "reps" ? "Run.Wod.MaxReps" : `Run.Wod.Max.${max}`);
  }
  if (emomPartInTurn(part)) return words.run("Run.Wod.InTurn");
  if (part.intervalSeconds === 60) return words.run("Run.Wod.Emom");
  return words.run("Run.Wod.EmomEvery", runLength(words, part.intervalSeconds));
}

/** The heading of a score: "AMRAP A · 14 min", "AMRAP · 12 min · Max distance", or "Fran · Rx". */
export function runScoreTitle(words: RunWords, part: WodPart, letter: string | null): string {
  if (partTextBenchmarkOf(words, part)) return partTextTitle(words, part);
  const name = `${runPartName(words, { part, letter }, null)} · `;
  if (part.type === "amrap") {
    const max = amrapPartMaxUnit(part);
    const asked = max === null || max === "reps" ? "" : ` · ${partTextMax(words, max)}`;
    return name + runLength(words, part.durationSeconds) + asked;
  }
  if (part.type === "emom") return name + emomLength(words, part);
  const cap = part.timeCapSeconds;
  return cap === null ? name : name + words.run("Run.Wod.CapOf", runLength(words, cap));
}

/** The label above the lines of a WOD; null when a buy-in or blocks head them. */
export function runWodLines(words: RunWords, part: WodPart): string | null {
  if (partTextHeadings(words, part).size > 0) return null;
  if (part.type === "for_time" || (part.type === "amrap" && amrapPartMaxUnit(part))) {
    return words.run("Run.Wod.Lines.ForTimePart");
  }
  if (part.type === "amrap") return words.run("Run.Wod.Lines.AmrapPart");
  return words.run(emomPartInTurn(part) ? "Run.Wod.Lines.InTurn" : "Run.Wod.Lines.EmomPart");
}

/** A movement of a WOD on the summary: its name and its round. */
export interface RunWodTile {
  readonly name: string;
  readonly scheme: string;
}

/** The movements of the round of a WOD, a quantity after the reps. */
export const runWodTiles = (words: RunWords, part: WodPart, movements: Movements): readonly RunWodTile[] =>
  movementTilesOf(part, movements, () => null, words, [])
    .filter((tile) => tile.name !== "Rest")
    .map(({ name, scheme, extra }) => ({ name, scheme: extra === null ? scheme : `${scheme} · ${extra}` }));

// --- A step ---

/** "arm" or "leg" when the reps of a step are those of each side. */
export const runStepSide = (words: RunWords, { part, movement }: RunStep): string | null =>
  movement === null ? null : partTextPerSide(words, part, movement);

/** The word after a number of reps: "reps par bras". */
export const runRepsWord = ({ run }: RunWords, side: string | null) =>
  run(side === "arm" ? "Run.Reps.arm" : side === "leg" ? "Run.Reps.leg" : "Run.Reps");

/** The quantities of a step that are neither its load nor its time. */
export const runStepOthers = (step: RunStep) =>
  (step.others ?? []).map((q) => `${runNumber(q.value)} ${quantityCode(q.unit)}`).join(" · ");

/** A step on the list of the session. */
export function runStepLine(words: RunWords, step: RunStep): string {
  const { part, kind, seconds, movement, reps, loadKg, pair } = step;
  if (kind === "rest") return `${words.run("Run.Rest")}${seconds === null ? "" : ` ${partTextDuration(seconds)}`}`;
  if (kind === "free") return part.description ?? "";
  if (sessionRunIsWod(part)) return runWodName(words, part);
  const said = [
    movement,
    reps === null
      ? sessionRunIsMaxSet(step)
        ? words.run("Run.Max.Line")
        : null
      : `${reps} ${runRepsWord(words, runStepSide(words, step))}`,
    loadKg && `${pair ? "2 × " : ""}${runNumber(loadKg)} kg`,
    seconds === null ? null : partTextDuration(seconds),
    runStepOthers(step) || null,
  ];
  return said.filter((text) => text !== null).join(" · ");
}

/** The skillset a step is coloured with: `skillsets` is `renfoPlannerSkillsets` of the skills the session is for. */
export function runStepSkillset(
  { part, movement }: RunStep,
  skillsets: Readonly<Record<string, string>>,
): string | null {
  const key = movementKeyOf(movement ?? "");
  return !part.isWarmup && Object.hasOwn(skillsets, key) ? (skillsets[key] ?? null) : null;
}

/** A rung of the ladder of a set. */
export interface RunRung {
  readonly name: string;
  readonly side: string | null;
  /** Done on a box: it takes the default height of the athlete. */
  readonly isBox: boolean;
}

/** The ladder of a step, the easiest first; null when it cannot be scaled. */
export const runRungs = (words: RunWords, step: RunStep): readonly RunRung[] | null =>
  runLadder(step, words.movements)?.map(({ name, unit }) => ({
    name,
    side: partTextPerSide(words, step.part, name),
    isBox: unit === "cm",
  })) ?? null;

// --- The bar, its plates, and what a session needs ---

/** What a set says of the plates of its load, `takenOut` being those of the session: « 20 + 2,5 par côté ». */
export function runLoading({ run }: RunWords, loadKg: Decimal, barKg: Decimal, takenOut: readonly Decimal[]): string {
  if (loadKg.lessThan(barKg)) return run("Run.Plates.Below");
  const side = barbellPlatesSide(loadKg, barKg, takenOut);
  if (!side) return run("Run.Plates.Inexact");
  return side.length === 0 ? run("Run.Plates.Bar") : run("Run.Plates.Side", side.map(runNumber).join(" + "));
}

/** One thing to take out: "2 × 24 kg", with « KB » under it. */
export interface RunGear {
  /** An implement of the catalogue. */
  readonly implement: string;
  readonly name: string;
  readonly note: string | null;
}

/** Plates of one weight, on both sides: "4 × 20 kg", with « 2 par côté » under it. */
export interface RunPlateGear {
  readonly plateKg: Decimal;
  readonly name: string;
  readonly note: string;
}

/** What the barbell needs with one bar. */
export interface RunBarGear {
  readonly name: string;
  readonly plates: readonly RunPlateGear[];
  /** « Barre seule », when it is. */
  readonly alone: string | null;
  /** The loads no plates give on this bar, each with why. */
  readonly unmade: readonly string[];
}

export interface RunGears {
  /** Null when no step uses the barbell. */
  readonly bar: RunBarGear | null;
  readonly others: readonly RunGear[];
}

/** What these steps need: the whole session, or one part before it starts. */
export function runGears(
  words: RunWords,
  equipment: readonly Equipment[],
  steps: readonly RunStep[],
  barKg: Decimal,
  takenOut: readonly Decimal[],
  movements: Movements,
): RunGears {
  const others = equipment
    .filter((e) => e.implement !== "barbell")
    .map(({ implement, count, loadKg }) => {
      const name = words.run(`Run.Equipment.${implement}` as RunWord);
      return loadKg
        ? { implement, name: `${count} × ${runNumber(loadKg)} kg`, note: name }
        : { implement, name, note: null };
    });
  const isBarUsed = others.length < equipment.length;
  const loads = runBarbellLoads(steps, movements, words.movements);
  return { bar: isBarUsed ? barGear(words, loads, barKg, takenOut) : null, others };
}

function barGear(words: RunWords, loads: readonly Decimal[], barKg: Decimal, takenOut: readonly Decimal[]): RunBarGear {
  const used = barbellPlatesUsed(loads, barKg, takenOut);
  const unmade = loads.filter((load) => !barbellPlatesMakes(load, barKg));
  const plates = used
    .filter((size, i) => !used[i - 1]?.equals(size))
    .map((plateKg) => {
      const count = used.filter((plate) => plate.equals(plateKg)).length;
      const name = `${2 * count} × ${runNumber(plateKg)} kg`;
      return { plateKg, name, note: words.run("Run.Plates.Side", String(count)) };
    });
  const isAlone = loads.length > 0 && used.length === 0 && unmade.length === 0;
  return {
    name: words.run("Run.Bar", runNumber(barKg)),
    plates,
    alone: isAlone ? words.run("Run.Plates.Bar") : null,
    unmade: unmade.map((load) => `${runLoading(words, load, barKg, takenOut)} : ${runNumber(load)} kg`),
  };
}
