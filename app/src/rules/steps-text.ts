import { frenchDay } from "./french";
import { partTextAboutMinutes, partTextTotal } from "./part-text";
import { partFormNumber, partFormParseNumber } from "./session-form";
import type { SessionError } from "./session-input";
import type { StepsBlock, StepsLift, StepsLine, StepsPart, StepsSetLine } from "./session-steps";
import { type StepsEntry, stepsIsFreeAlone } from "./steps-flow";
import {
  type StepsProblem,
  stepsEmomSeconds,
  stepsExtraOf,
  stepsForceSeconds,
  stepsInBlocks,
  stepsIsCapped,
  stepsLineMax,
  stepsMaxOf,
  stepsMaxUnit,
  stepsPercentOf,
  stepsRoundsGiven,
  stepsSecondsOf,
  stepsSoleRounds,
  stepsTopLoad,
  stepsTurnOf,
  stepsUnitOf,
} from "./steps-rules";

// wwwroot/assets/steps.js, its words: a part being entered, its movements and its score, before there is a session that
// PartText could write.

/** The texts it needs, by the keys of the site. */
export type StepsTextKey =
  | "Type.Amrap"
  | "Type.ForTime"
  | "Type.Emom"
  | "Type.Strength"
  | "Type.Accessory"
  | "Type.Rest"
  | "Steps.Type.Text"
  | "Tag.ForTimeCap"
  | "Tag.Warmup"
  | "Set.Warmup"
  | "Side.arm"
  | "Side.leg"
  | "Unit.Reps"
  | "MaxReps"
  | `Max.${"cal" | "m"}`
  | `Steps.Emom.Max.${"reps" | "cal"}`
  | "Steps.Renfo.Max.Done"
  | `Steps.Round.MaxAlone.${"cal" | "m"}`
  | "BuyIn.Of"
  | "Block"
  | "Block.Rounds.One"
  | "Block.Rounds.Other"
  | "Score.Reps.One"
  | "Score.Reps.Other"
  | "Score.Amrap.Rounds"
  | "Score.Amrap.Extra"
  | "Steps.Score.Capped"
  | "Score.CappedDone.One"
  | "Score.CappedDone.Other"
  | "Steps.Force.Line"
  | "Steps.Force.Line.Plain"
  | "Edit.Sets.Range"
  | "Plan.Hold.Time"
  | "Steps.Text.Empty"
  | "Steps.Round.Empty"
  | "Steps.Round.MaxAlone"
  | "Steps.Force.Empty"
  | "Steps.Force.NoMax"
  | "Steps.Force.Load.Unknown"
  | "Steps.Force.Load.Max"
  | "Tag.Estimated"
  | "Tag.SetRest"
  | "Steps.Force.Hint"
  | "Steps.Force.Hint.Estimated"
  | "Steps.Emom.Minute.One"
  | "Steps.Emom.Minute.Two"
  | "Steps.Emom.Minute.Other"
  | "Steps.Emom.TooLong"
  | "Steps.Emom.Turns"
  | "Steps.Emom.Turns.Rest"
  | "LastRound.Error"
  | "Steps.Title"
  | "Choose.Free"
  | "New.Eyebrow.Renfo"
  | "Filled.Skills.Eyebrow"
  | "Filled.Lifts.Eyebrow"
  | "Filled.Pr.Eyebrow"
  | "Part"
  | "Steps.Parts.One"
  | "Steps.Parts.Other"
  | `Error.${Capitalize<SessionError>}`;

export interface StepsText {
  readonly text: (key: StepsTextKey, ...slots: string[]) => string;
  /** The side its reps are of in a Renfo, by the name of the movement (`SeedMovement.perSide`); null for any other. */
  readonly side: (movement: string) => string | null;
  /** Off, a warm-up is not said (`WarmupEnabled`). */
  readonly warmupEnabled: boolean;
  /** The seconds a loaded hold is held: `RENFO_PLANNER_HOLD_SECONDS` and its maximum. */
  readonly hold: readonly [least: number, most: number];
}

/** "1:30". */
const clock = (seconds: number) => `${Math.trunc(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;

const times = (count: number, words: string) => (count > 1 ? `${count} × ${words}` : words);

const alike = (values: readonly string[]) => values.every((value) => value === values[0]);

const repsSaid = (count: number, { text }: StepsText) =>
  text(count === 1 ? "Score.Reps.One" : "Score.Reps.Other", String(count));

const TYPES = {
  amrap: "Type.Amrap",
  for_time: "Type.ForTime",
  emom: "Type.Emom",
  strength: "Type.Strength",
  accessory: "Type.Accessory",
  rest: "Type.Rest",
  free_form: "Steps.Type.Text",
} as const;

export const stepsTypeName = (type: StepsPart["type"], { text }: StepsText) => text(TYPES[type]);

/** « For Time · cap 15′ », « 3× Renfo », « Repos 2:00 » or « 2× AMRAP 12′ ». */
export function stepsTitleOf(part: StepsPart, words: StepsText): string {
  const title = plainTitle(part, words);
  return part.warm && words.warmupEnabled ? words.text("Tag.Warmup", title) : title;
}

function plainTitle(part: StepsPart, words: StepsText): string {
  const type = stepsTypeName(part.type, words);
  const counted = Number(part.times) > 1 ? `${Number(part.times)}× ` : "";
  if (part.attempt) return `${counted}${part.attempt}`;
  switch (part.type) {
    case "for_time":
      return part.withCap ? words.text("Tag.ForTimeCap", `${part.cap}′`) : type;
    case "accessory": {
      // The rounds of several blocks are on its tiles.
      const rounds = stepsSoleRounds(part);
      return `${rounds > 1 ? `${rounds}× ` : ""}${type}`;
    }
    case "rest":
      return `${type} ${clock(Number(part.rest))}`;
    case "free_form":
      return type;
    case "strength": {
      const seconds = stepsForceSeconds(part);
      if (seconds === null) return `${counted}${type} ${part.duration}′`;
      const title = words.text("Tag.Estimated", `${counted}${type}`, partTextAboutMinutes(seconds));
      return words.text("Tag.SetRest", title, clock(Number(part.setRest)));
    }
    default:
      return `${counted}${type} ${part.every ? Math.round(stepsEmomSeconds(part) / 60) : part.duration}′`;
  }
}

// --- A movement ---

/** The name of a movement on its line: « Repos » for a rest. */
export const stepsNameOf = ({ rests, name }: StepsLine, words: StepsText) =>
  rests ? stepsTypeName("rest", words) : name;

/** The side goes after the reps, on a line of its own on a tile. */
const sided = (words: string, side: string, short: boolean) => (side ? `${words}${short ? "\n" : " "}${side}` : words);

/** « par bras » for a movement of a Renfo done one side after the other; blank for any other. */
function sideOf(part: StepsPart, line: StepsLine, words: StepsText): string {
  const side = part.type === "accessory" ? words.side(line.name) : null;
  return side === "arm" ? words.text("Side.arm") : side === "leg" ? words.text("Side.leg") : "";
}

/**
 * « 15 reps · 9 kg », or « 15 · 9 kg » when it is `short`, on a tile; « 0:30 · 60 cm » in an EMOM. A tile may have
 * several lines.
 */
export const stepsLineSaid = (
  part: StepsPart,
  line: StepsLine,
  words: StepsText,
  short = false,
  /** Reps that differ are written « 21-15-9 », as on a tile. */
  dashed = short,
): string => said(line, words, short, sideOf(part, line, words), dashed);

/** « Max reps », « Max cal » or « Max distance ». */
export function stepsMaxSaid(line: StepsLine, { text }: StepsText): string {
  const unit = stepsLineMax(line);
  return text(unit === "reps" ? "MaxReps" : `Max.${unit}`);
}

/** « 0:30 » of a movement of an EMOM or a Renfo, « 1:00 · max reps » in max. */
export function stepsTimeSaid(line: StepsLine, { text }: StepsText, separator = " · "): string {
  const time = clock(Number(line.seconds));
  if (!line.max) return time;
  return `${time}${separator}${text(stepsLineMax(line) === "cal" ? "Steps.Emom.Max.cal" : "Steps.Emom.Max.reps")}`;
}

function said(line: StepsLine, words: StepsText, short: boolean, side: string, dashed: boolean): string {
  if (line.rests) {
    const each = line.rests.map((seconds) => (seconds === "" ? "–" : clock(Number(seconds))));
    return alike(each) ? times(each.length, each[0] ?? "") : each.join(" · ");
  }
  if (line.rows) {
    const hold = line.hold && times(line.rows.length, words.text("Plan.Hold.Time", ...words.hold.map(String)));
    return [hold, rowsSaid(line, words, short, side, dashed)].filter(Boolean).join(" · ");
  }
  const { count, n, max, load, value, pair, kg, kgPair } = line;
  const counted =
    count === "s"
      ? stepsTimeSaid(line, words)
      : count === "reps"
        ? sided(short ? n : repsSaid(Number(n), words), side, short)
        : `${n} ${count}`;
  const one = [
    max && count !== "s" ? stepsMaxSaid(line, words) : counted,
    load && value ? `${value} ${load === "box" ? "cm" : "kg"}${pair ? " ×2" : ""}` : "",
    count === "s" && kg ? `${kg} kg${kgPair ? " ×2" : ""}` : "",
  ];
  return times(Number(line.series), one.filter(Boolean).join(side && short && count === "reps" ? "\n" : " · "));
}

const numberOf = (typed: string) => Number(partFormParseNumber(typed)?.toString() ?? 0);

/**
 * « 4 × 10 reps · 17,5 kg ×2 », or « 10 · 8 · 10 · 12 reps · 20 à 40 kg » when the sets differ. In max reps,
 * « 12 · 9 · 8 reps · max », and « 3 × max reps » until they are done.
 */
function rowsSaid(
  { cols, rows, max }: StepsLine,
  words: StepsText,
  short: boolean,
  side: string,
  dashed: boolean,
): string {
  const all = (cols ?? []).map((unit, c) => {
    const values = (rows ?? []).map(({ v }) => v[c] ?? "");
    const given = values.filter((value) => value !== "");
    if (max && unit === "reps" && given.length === 0) {
      return sided(times(values.length, words.text("Steps.Emom.Max.reps")), side, short);
    }
    if (given.length === 0) return "";
    if (unit === "kg" || unit === "cm") {
      const sorted = given.toSorted((one, other) => numberOf(one) - numberOf(other));
      const [least = "", most = ""] = [sorted[0], sorted.at(-1)];
      const pair = unit === "kg" && rows?.some((row) => row.pair) ? " ×2" : "";
      return `${least === most ? least : words.text("Edit.Sets.Range", least, most)} ${unit}${pair}`;
    }
    const inTime = unit === "s" && given.every((value) => /^[0-9]+$/.test(value));
    const beside = unit === "reps" ? side : "";
    // « 21-15-9 » on a tile.
    if (dashed && unit === "reps" && given.length === values.length && !alike(values)) {
      return sided(values.join("-"), beside, short);
    }
    const measure = (value: string) => (value === "" ? "–" : inTime ? clock(Number(value)) : value);
    const [first = ""] = values;
    if (!alike(values)) return sided(`${values.map(measure).join(" · ")}${inTime ? "" : ` ${unit}`}`, beside, short);
    const each =
      unit === "reps" ? (short ? first : repsSaid(Number(first), words)) : inTime ? measure(first) : `${first} ${unit}`;
    return sided(times(values.length, each), beside, short);
  });
  const isDone = max && rows?.some(({ v }) => v[cols?.indexOf("reps") ?? -1]);
  return [...all, isDone ? words.text("Steps.Renfo.Max.Done") : ""].filter(Boolean).join(side && short ? "\n" : " · ");
}

/** « 4 × 5 à 75 % », or « 4 × 5 » for sets with no %. */
export function stepsSetsSaid({ sets, reps, pct, warm }: StepsSetLine, { text, warmupEnabled }: StepsText): string {
  const line = pct ? text("Steps.Force.Line", sets, reps, pct) : text("Steps.Force.Line.Plain", sets, reps);
  return warm && warmupEnabled ? `${line} ${text("Set.Warmup")}` : line;
}

/** « 100 kg », « max 140 kg » when the loads differ, or « charge non notée ». */
export function stepsLoadSaid(line: StepsSetLine, { text }: StepsText): string {
  const load = stepsTopLoad(line);
  if (!load) return text("Steps.Force.Load.Unknown");
  return line.loads ? text("Steps.Force.Load.Max", load) : `${load} kg`;
}

/** Under the load of the sets of a lift, where it comes from: « 75 % de 120 kg, arrondi à 2,5 kg. »; blank without a %. */
export function stepsLoadHint(lift: StepsLift, pct: string, { text }: StepsText): string {
  const [max, percent] = [stepsMaxOf(lift), stepsPercentOf(pct)];
  if (!max) return text("Steps.Force.NoMax");
  if (percent === null) return "";
  const key = lift.estimated ? "Steps.Force.Hint.Estimated" : "Steps.Force.Hint";
  return text(key, String(percent), `${partFormNumber(max)} kg`);
}

// --- The tiles of a part ---

export interface StepsTile {
  /** The name of the movement, which draws its figure. */
  readonly movement: string;
  readonly rest: boolean;
  readonly scheme: string;
}

const isSets = (line: StepsLine | StepsSetLine): line is StepsSetLine => "sets" in line;
const linesOf = (block: StepsBlock) => block.lines.filter((line): line is StepsLine => !isSets(line));

/** A number stays with its unit: a tile is narrow. */
const unbroken = (words: string) => words.replace(/([0-9]) (?=[a-z])/g, "$1\u00a0");

/** Its buy-in first, then one round: « 3 × 10 » in a block of 3 rounds. For a Force part, the heaviest sets of each lift. */
export function stepsTilesOf(part: StepsPart, words: StepsText): readonly StepsTile[] {
  if (part.type === "strength") {
    return part.blocks.flatMap(({ lift, lines }) => {
      const [first, ...others] = lines.filter(isSets);
      if (!lift || !first) return [];
      const top = others.reduce(
        (most, line) => (numberOf(stepsTopLoad(line)) > numberOf(stepsTopLoad(most)) ? line : most),
        first,
      );
      return [{ movement: lift.name, rest: false, scheme: `${top.sets}\u00a0×\u00a0${top.reps}` }];
    });
  }
  const tile = (line: StepsLine, scheme: string): StepsTile => ({
    movement: line.name,
    rest: line.rests !== null,
    scheme,
  });
  // The minute that each movement of an EMOM lasts is not said.
  const minutes = part.type === "emom" && part.lines.every((line) => line.seconds === "60");
  const buyIn = part.withBuyIn ? part.buyIn : [];
  const blocks = stepsInBlocks(part) ? part.blocks : [{ rounds: "1", lift: null, lines: part.lines }];
  return [
    ...buyIn.map((line) => tile(line, words.text("BuyIn.Of", unbroken(stepsLineSaid(part, line, words, true))))),
    ...blocks.flatMap((block) =>
      linesOf(block).map((line) => {
        const each = minutes ? withoutTime(line, words) : stepsLineSaid(part, line, words, true);
        return tile(line, `${Number(block.rounds) > 1 ? `${block.rounds}\u00a0×\u00a0` : ""}${unbroken(each)}`);
      }),
    ),
  ];
}

/**
 * Of a movement that lasts a minute in an EMOM, its max if it has one, and its load. As steps.js, with « 10 » before it: the number that a
 * movement starts with, which an EMOM never asks for.
 */
const withoutTime = (line: StepsLine, words: StepsText) =>
  said({ ...line, count: line.max ? stepsLineMax(line) : "" }, words, true, "", true);

/** « Bloc 2 · 3 rounds », and what its movements are: « 10 Pull-up, 0:30 Plank ». */
export function stepsBlockSaid(part: StepsPart, place: number, words: StepsText) {
  const block = part.blocks[place];
  const rounds = /^[1-9][0-9]?$/.test(block?.rounds ?? "") ? Number(block?.rounds) : null;
  const title = [
    words.text("Block", String(place + 1)),
    ...(rounds === null ? [] : [words.text(rounds === 1 ? "Block.Rounds.One" : "Block.Rounds.Other", String(rounds))]),
  ].join(" · ");
  const lines = (block ? linesOf(block) : []).map((line) => {
    const { rests, count, seconds, n } = line;
    const amount = rests
      ? clock(Number(rests[0]))
      : count === "s"
        ? clock(Number(seconds))
        : count === "reps"
          ? n
          : `${n} ${count}`;
    return [amount, stepsNameOf(line, words), count === "reps" ? sideOf(part, line, words) : ""]
      .filter(Boolean)
      .join(" ");
  });
  return { title, lines: lines.join(", ") };
}

/** How many times the movements of an EMOM are gone through: « 4 fois », or « 3 fois, puis 1:00 ». */
export function stepsTurnsSaid(part: StepsPart, { text }: StepsText): string {
  const [total, turn] = [Number(part.duration) * 60, stepsTurnOf(part.lines)];
  const [whole, left] = [String(Math.trunc(total / turn)), total % turn];
  return left === 0 ? text("Steps.Emom.Turns", whole) : text("Steps.Emom.Turns.Rest", whole, clock(left));
}

// --- The score ---

/** « 7t + 3 », « 130 reps », « 13:42 » or « Cap + 12 ». */
export function stepsScoreSaid(part: StepsPart, words: StepsText): string {
  const { text } = words;
  const { done, missing, time, total } = part.score;
  if (part.type === "for_time") {
    if (!stepsIsCapped(part)) return clock(stepsSecondsOf(time));
    if (done === null) return text("Steps.Score.Capped", missing || "0");
    return text(done === "1" ? "Score.CappedDone.One" : "Score.CappedDone.Other", done || "0");
  }
  const inReps = stepsUnitOf(part) === "reps";
  const whole = (value: string, digits: number) =>
    /^[0-9]+$/.test(value.trim()) && Number(value) < 10 ** digits ? Number(value) : 0;
  const extra = inReps ? whole(total, 5) : stepsExtraOf(part);
  const rounds = inReps ? 0 : whole(stepsRoundsGiven(part), 3);
  if (rounds === 0) {
    const max = stepsMaxUnit(part) ?? "reps";
    return max === "reps" ? repsSaid(extra, words) : partTextTotal(extra, max);
  }
  return extra === 0
    ? text("Score.Amrap.Rounds", String(rounds))
    : text("Score.Amrap.Extra", String(rounds), String(extra));
}

// --- What is wrong ---

/** « Error.TimeRequired » for `timeRequired`. */
export const stepsErrorKey = (code: SessionError) =>
  `Error.${code.charAt(0).toUpperCase()}${code.slice(1)}` as `Error.${Capitalize<SessionError>}`;

const french = new Intl.ListFormat("fr");

/** Why « Continuer » stays on the page. */
export function stepsProblemSaid(problem: StepsProblem, { text }: StepsText): string {
  switch (problem.code) {
    case "textRequired":
      return text("Steps.Text.Empty");
    case "movementRequired":
      return text("Steps.Round.Empty");
    case "setsRequired":
      return text("Steps.Force.Empty");
    case "minuteNotFilled": {
      const { lines, seconds } = problem;
      const key = lines.length === 1 ? "One" : lines.length === 2 ? "Two" : "Other";
      return text(`Steps.Emom.Minute.${key}`, french.format(lines.map(({ name }) => name)), String(seconds));
    }
    case "turnOverTotal":
      return text("Steps.Emom.TooLong", clock(problem.seconds), clock(problem.total));
    case "maxNotAlone": {
      const unit = stepsLineMax(problem.line);
      return text(unit === "reps" ? "Steps.Round.MaxAlone" : `Steps.Round.MaxAlone.${unit}`, problem.line.name);
    }
    default:
      return text(stepsErrorKey(problem.code));
  }
}

/** Above the title of each page: « WOD libre · Partie 2 · For Time ». The page of the RPE has its own. */
export function stepsEyebrow(entry: StepsEntry, words: StepsText): string {
  const { text } = words;
  const { at, parts, renfo, title, proposal } = entry;
  const part = parts[at.part];
  const number = text("Part", String(at.part + 1));
  if (proposal && (at.step === "summary" || at.step === "end")) {
    if (proposal.picks) return text("Filled.Pr.Eyebrow");
    return text(proposal.lifts.length > 0 ? "Filled.Lifts.Eyebrow" : "Filled.Skills.Eyebrow");
  }
  if (at.step === "part") return number;
  const ofPart = [number, ...(at.step !== "type" && part ? [stepsTypeName(part.type, words)] : [])];
  if (title !== null) return ["parts", "end", "rpe", "summary"].includes(at.step) ? title : ofPart.join(" · ");
  if (stepsIsFreeAlone(entry) && at.step !== "type") {
    return text(at.step === "round" || at.step === "end" ? "New.Eyebrow.Renfo" : "Choose.Free");
  }
  // The sets of a lift are asked under its name.
  if (at.step === "series" && part) {
    return [stepsTypeName(part.type, words), part.blocks[at.block ?? 0]?.lift?.name ?? ""].join(" · ");
  }
  const last = () => {
    if (at.step === "summary") return [];
    if (at.step === "end" && parts.length === 1) return parts.map((each) => stepsTitleOf(each, words));
    if (at.step === "parts" || at.step === "end") {
      return [parts.length === 1 ? text("Steps.Parts.One") : text("Steps.Parts.Other", String(parts.length))];
    }
    const inBlock =
      part && stepsInBlocks(part) && part.blocks.length > 1 && ["round", "moves", "figures"].includes(at.step);
    return [...ofPart, ...(inBlock ? [text("Block", String((at.block ?? 0) + 1))] : [])];
  };
  return [text(renfo ? "Choose.Free" : "Steps.Title"), ...last()].join(" · ");
}

/** « Jeu. 24 déc. 2026, 18:30 » for "2026-12-24T18:30". */
export function stepsDaySaid(performed: string): string {
  if (performed === "") return "";
  const said = `${frenchDay(performed.slice(0, 10), "ddd d MMM yyyy")}, ${performed.slice(11, 16)}`;
  return said.charAt(0).toUpperCase() + said.slice(1);
}
