import {
  type Benchmark,
  type BenchmarkCatalogue,
  type BenchmarkLevel,
  type BenchmarkVersion,
  benchmarkCatalogueFind,
  benchmarkFits,
  benchmarkVersion,
} from "./benchmark-catalogue";
import type { PrescriptionDifference } from "./benchmark-prescription";
import { Decimal } from "./decimal";
import { frenchNumber } from "./french";
import { metresChoiceOf } from "./metres";
import { type Movements, movementKeyOf } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import { type QuantityUnit, quantityCode } from "./quantity";
import {
  amrapPartMaxUnit,
  emomPartShowsIntervals,
  emomPartTotalSeconds,
  type MaxUnit,
  type PartLine,
  type PartMovement,
  partMovementIsMaxSet,
  partMovementOrderedQuantities,
  type Session,
  type SessionPart,
  type SetGroup,
  type StrengthPart,
  sessionPartBlocks,
  sessionPartCanBeWarmup,
  sessionPartLines,
  strengthPartGroupedSets,
  strengthPartHeaviest,
  strengthPartLiftIds,
} from "./session";
import { sessionDateHeading } from "./session-date";
import { sessionTextWrite } from "./session-text";
import type { SkillCatalogue } from "./skill-catalogue";
import { trim } from "./strings";

// Pages/Sessions/PartText.cs: a part in words, its title, its lines and its score. What a part changes against its
// benchmark (`Words`, `MarkedLine`) is in part-text-differences.ts (#1079).

/** The texts it needs, by the keys of the site. */
export type PartTextKey =
  | "Type.Amrap"
  | "Type.ForTime"
  | "Type.Emom"
  | "Type.Strength"
  | "Type.Accessory"
  | "Type.Rest"
  | "Type.FreeForm"
  | "Tag.ForTimeCap"
  | "Tag.Estimated"
  | "Tag.SetRest"
  | "Set.Group.Max"
  | "Set.Group.Unknown"
  | "Tag.Warmup"
  | "Side.arm"
  | "Side.leg"
  | "Name.Renfo"
  | "Benchmark.Name"
  | `Benchmark.Level.${BenchmarkLevel}`
  | "Block.Rounds.One"
  | "Block.Rounds.Other"
  | "Block.Then"
  | "BuyIn"
  | "BuyIn.Of"
  | "BuyIn.Then"
  | "Run.Wod.Lines.AmrapPart"
  | "MaxReps"
  | "MaxReps.Line"
  | "MaxReps.Done"
  | `Max.${"cal" | "m"}`
  | `Max.${"cal" | "m"}.Line`
  | "Score.Strength"
  | "Score.Capped.One"
  | "Score.Capped.Other"
  | "Score.CappedDone.One"
  | "Score.CappedDone.Other"
  | "Score.Reps.One"
  | "Score.Reps.Other"
  | "Score.Amrap.Rounds"
  | "Score.Amrap.Extra"
  | "Load"
  | "Set.Group"
  | "Set.Percent"
  | "Set.Warmup"
  | "Set.Failed"
  | "Fact.Intervals.Value"
  | "Modified.Tag"
  | "Share.Score"
  | "Share.Heading"
  | "Share.InPlaceOf"
  | "List.Date";

/** What every function here takes first, as the constructor of the C#. */
export interface PartText {
  /** Reads a text and fills its slots: `partTexts` of src/texts. */
  readonly text: (key: PartTextKey, ...slots: string[]) => string;
  /** The name of a skillset, by its key: `Skillset.*` of the site. */
  readonly skillsetName: (skillset: string) => string;
  /** The setting of the site, on by default: whether a warm-up is marked. */
  readonly warmupEnabled: boolean;
  readonly skills: SkillCatalogue;
  readonly benchmarks: BenchmarkCatalogue;
  readonly movements: MovementCatalogue;
  /** For the comparison with the C#: the sets of a Force part whose loads differ are apart. */
  readonly asSite?: true;
}

/** "arm" or "leg" when the reps of this movement are those of each side: in a Renfo only. */
export const partTextPerSide = ({ movements }: PartText, part: SessionPart, movement: string): string | null =>
  part.type === "accessory" ? (movementCatalogueFind(movements, movementKeyOf(movement))?.perSide ?? null) : null;

/** "par bras" or "par jambe" for such a movement with reps; null otherwise. */
export function partTextSide(self: PartText, part: SessionPart, movements: Movements, sets: PartLine): string | null {
  if (sets.every((s) => s.reps === null && !partMovementIsMaxSet(part, s))) return null;
  const side = partTextPerSide(self, part, partTextLiftName(movements, sets[0].movementId));
  return side === null ? null : self.text(side === "arm" ? "Side.arm" : "Side.leg");
}

/**
 * The benchmark and version a part is an attempt of; null for any other part, and for one whose key the catalogue no
 * longer knows or whose type no longer fits, which is then shown as an ordinary part.
 */
export function partTextBenchmarkOf(
  { benchmarks }: PartText,
  part: SessionPart,
): { readonly benchmark: Benchmark; readonly version: BenchmarkVersion } | null {
  const benchmark = benchmarkCatalogueFind(benchmarks, part.benchmarkKey);
  if (!benchmark || part.benchmarkVersion === null || !benchmarkFits(benchmark, part)) return null;
  return { benchmark, version: benchmarkVersion(benchmark, part.benchmarkVersion) };
}

/** "Fran · Rx". */
export const partTextBenchmarkName = ({ text }: PartText, benchmark: Benchmark, version: BenchmarkVersion) =>
  text("Benchmark.Name", benchmark.name, text(`Benchmark.Level.${version.level}`));

/** A done session as text to paste in a message, under `title`: see `sessionTextWrite`. */
export function partTextShared(
  self: PartText,
  title: string,
  session: Session,
  movements: Movements,
  differences: (part: SessionPart) => readonly PrescriptionDifference[] | null,
): string {
  const { text } = self;
  return sessionTextWrite(title, session, movements, differences, {
    head: (part) => head(self, part),
    score: (part) => partTextScore(self, part, movements),
    scoreLine: (score) => text("Share.Score", score),
    intervals: (part) => {
      const cut = partTextIntervals(part);
      return cut && text("Fact.Intervals.Value", String(cut.count), String(cut.seconds));
    },
    headings: (part) => partTextHeadings(self, part),
    rounds: (rounds) => partTextBlock(self, 0, rounds),
    heading: (heading) => text("Share.Heading", heading),
    // A pair of bells is spaced, as the tiles write it: "2 × 22,5 kg".
    line: (part, sets) => partTextLine(self, part, movements, sets).replaceAll("2×", "2 × "),
    liftName: (_, lift) => partTextLiftName(movements, lift),
    sets: (part, lift) =>
      partTextGroups(self, part, lift).map(
        (group) =>
          setGroup(self, group) +
          mark(self, group.warmup) +
          (group.loads ? ` : ${loadsShared(self, group)}` : group.failed ? ` · ${text("Set.Failed")}` : ""),
      ),
    inPlaceOf: (movement) => text("Share.InPlaceOf", movement),
    modified: text("Modified.Tag"),
  });
}

/**
 * The title of a part with its type, or the name of its benchmark, in capitals: "FORCE 15′", "FRAN · Rx". A Renfo done
 * several times leaves them to the line of its rounds.
 */
function head(self: PartText, part: SessionPart): string {
  const attempt = partTextBenchmarkOf(self, part);
  if (attempt) {
    const { benchmark, version } = attempt;
    return partTextTimes(part) + inCapitals(partTextBenchmarkName(self, benchmark, version), benchmark.name);
  }
  const title = partTextHeading(self, part);
  const several = part.type === "accessory" && part.blockRounds === null;
  return inCapitals(several ? title.slice(partTextTimes(part).length) : title, typeName(self, part));
}

const inCapitals = (text: string, word: string) => text.replaceAll(word, () => word.toUpperCase());

/**
 * "Renfo Tirage", the name of a Renfo planned for these skills, its skillsets in the order of the tree; "Renfo Back
 * squat, Deadlift" for one planned for these lifts, by their names in the order chosen; null when there is neither.
 */
export function partTextRenfoName(
  { text, skills, skillsetName }: PartText,
  plannedSkills: readonly string[],
  plannedLifts: readonly string[],
): string | null {
  if (plannedLifts.length > 0) return text("Name.Renfo", plannedLifts.join(", "));
  const skillsets = skills.skillsets.filter((s) => s.skills.some(({ key }) => plannedSkills.includes(key)));
  return skillsets.length === 0 ? null : text("Name.Renfo", skillsets.map((s) => skillsetName(s.key)).join(" + "));
}

/**
 * What a session is named by, to be joined with " + ": each part but the rests as `title` says it, and the name of a
 * planned Renfo in place of all its Renfo parts. `plannedLifts` are names, `parts` are in order.
 */
export function partTextNames(
  self: PartText,
  plannedSkills: readonly string[],
  plannedLifts: readonly string[],
  parts: readonly SessionPart[],
  title: (part: SessionPart) => string,
): readonly string[] {
  const all = parts.filter((p) => p.type !== "rest");
  const others = all.filter((p) => p.type !== "accessory");
  const renfo = others.length < all.length ? partTextRenfoName(self, plannedSkills, plannedLifts) : null;
  return renfo === null ? all.map(title) : [renfo, ...others.map(title)];
}

const twoDigits = (value: number) => String(value).padStart(2, "0");

/** m:ss, as an athlete says a time: "8:42", "12:00", "120:00". */
export const partTextDuration = (seconds: number) => `${Math.trunc(seconds / 60)}:${twoDigits(seconds % 60)}`;

/** A duration in minutes with a prime, seconds only when not zero: "12′", "12′30″". */
export const partTextMinutes = (seconds: number) =>
  `${Math.trunc(seconds / 60)}′${seconds % 60 === 0 ? "" : `${twoDigits(seconds % 60)}″`}`;

/** "2× AMRAP 12′", "EMOM 10′", "For Time · cap 15′", "For Time", "2× Force 10′", "Repos 2:00", "Libre". */
export function partTextTitle(self: PartText, part: SessionPart): string {
  const attempt = partTextBenchmarkOf(self, part);
  if (attempt) return partTextTimes(part) + partTextBenchmarkName(self, attempt.benchmark, attempt.version);
  return marked(self, part, partTextTimes(part) + titleOf(self, part));
}

/** The title above what the part holds: "Force ≈ 17′ · repos 1:30" for a Force part timed by its rests. */
export const partTextHeading = (self: PartText, part: SessionPart): string => {
  const title = partTextTitle(self, part);
  return part.type === "strength" && part.setRestSeconds !== undefined
    ? self.text("Tag.SetRest", title, partTextDuration(part.setRestSeconds))
    : title;
};

/** An estimated duration, to the nearest minute: "17′". */
export const partTextAboutMinutes = (seconds: number) => `${Math.max(1, Math.round(seconds / 60))}′`;

function titleOf(self: PartText, part: SessionPart): string {
  const type = typeName(self, part);
  switch (part.type) {
    case "amrap":
      return `${type} ${partTextMinutes(part.durationSeconds)}`;
    case "for_time":
      return part.timeCapSeconds === null ? type : self.text("Tag.ForTimeCap", partTextMinutes(part.timeCapSeconds));
    case "emom":
      return `${type} ${partTextMinutes(emomPartTotalSeconds(part))}`;
    case "rest":
      return `${type} ${partTextDuration(part.restSeconds)}`;
    case "strength":
      if (part.capSeconds === null) return type;
      return part.setRestSeconds === undefined
        ? `${type} ${partTextMinutes(part.capSeconds)}`
        : self.text("Tag.Estimated", type, partTextAboutMinutes(part.capSeconds));
    default:
      return type;
  }
}

/** The heaviest load of each lift of a Force part, "Back squat 90 kg". */
export const partTextHeaviestLifts = (self: PartText, part: StrengthPart, movements: Movements): readonly string[] =>
  strengthPartHeaviest(part).map((h) =>
    h.loadKg
      ? self.text("Score.Strength", partTextLiftName(movements, h.liftId), partTextKilograms(self, h.loadKg))
      : partTextLiftName(movements, h.liftId),
  );

/**
 * What a part is made of, one entry per line: the lifts of a Force part with their sets, else the lines of its text, then
 * its movement lines.
 */
export function partTextContents(self: PartText, part: SessionPart, movements: Movements): readonly string[] {
  if (part.type === "strength") {
    return strengthPartLiftIds(part).map(
      (id) => `${partTextLiftName(movements, id)} ${partTextSets(self, part, id).join(", ")}`,
    );
  }
  const description = (part.description ?? "")
    .split("\n")
    .map(trim)
    .filter((line) => line !== "");
  return [
    ...description,
    ...sessionPartBlocks(part).flatMap((block, at) => [
      ...(part.blockRounds === null ? [] : [partTextBlock(self, at, block.rounds)]),
      ...block.lines
        .filter(([first]) => movements.has(first.movementId))
        .map((sets) => {
          const line = partTextLine(self, part, movements, sets);
          return sets[0].isBuyIn ? partTextBuyIn(self, line) : line;
        }),
    ]),
  ];
}

/** What heads the lines of a block: "3 rounds", then "Puis 2 rounds". */
export function partTextBlock({ text }: PartText, at: number, rounds: number): string {
  const said = text(rounds === 1 ? "Block.Rounds.One" : "Block.Rounds.Other", String(rounds));
  return at === 0 ? said : text("Block.Then", said);
}

/** What heads each group of lines, by the index of its first line: a buy-in and the rounds, or the blocks. */
export function partTextHeadings(self: PartText, part: SessionPart): ReadonlyMap<number, string> {
  const headings = new Map<number, string>();
  if (part.blockRounds !== null) {
    let line = 0;
    for (const [at, block] of sessionPartBlocks(part).entries()) {
      headings.set(line, partTextBlock(self, at, block.rounds));
      line += block.lines.length;
    }
    return headings;
  }
  const buyIn = sessionPartLines(part).filter(([first]) => first.isBuyIn).length;
  return buyIn === 0 ? headings : headings.set(0, self.text("BuyIn")).set(buyIn, partTextAfterBuyIn(self, part));
}

/** "Buy-in 15 cal": what an AMRAP asks once before its rounds. */
export const partTextBuyIn = ({ text }: PartText, asked: string) => text("BuyIn.Of", asked);

/** "Max reps", "Max cal" or "Max distance", in the place of the figures of a movement that has none to give. */
export const partTextMax = ({ text }: PartText, unit: MaxUnit) => text(unit === "reps" ? "MaxReps" : `Max.${unit}`);

/** What heads the lines that follow a buy-in: "Un tour", or "Ensuite" for a movement in max. */
export const partTextAfterBuyIn = ({ text }: PartText, part: SessionPart) =>
  text(maxOf(part) ? "BuyIn.Then" : "Run.Wod.Lines.AmrapPart");

/** The type, with "2× " before it when the part was done more than once. */
export const partTextType = (self: PartText, part: SessionPart) =>
  marked(self, part, partTextTimes(part) + typeName(self, part));

/** "Renfo · échauffement" for a warm-up part. */
const marked = (self: PartText, part: SessionPart, title: string) =>
  self.warmupEnabled && sessionPartCanBeWarmup(part) && part.isWarmup ? self.text("Tag.Warmup", title) : title;

/** A warm-up set of a Renfo part; a WOD has none. */
const isWarm = (self: PartText, part: SessionPart, set: PartMovement) =>
  self.warmupEnabled && sessionPartCanBeWarmup(part) && set.isWarmup;

/** " (éch.)" after a warm-up set. */
const mark = ({ text }: PartText, warmup: boolean) => (warmup ? ` ${text("Set.Warmup")}` : "");

/** "3× " when the part was done 3 times, else nothing. */
export const partTextTimes = (part: SessionPart) => (part.times > 1 ? `${part.times}× ` : "");

const TYPES = {
  amrap: "Type.Amrap",
  for_time: "Type.ForTime",
  emom: "Type.Emom",
  strength: "Type.Strength",
  accessory: "Type.Accessory",
  rest: "Type.Rest",
  free_form: "Type.FreeForm",
} as const;

const typeName = ({ text }: PartText, part: SessionPart) => text(TYPES[part.type]);

/** What a line is asked for as many as possible of, in an AMRAP or an EMOM; null otherwise. */
export const partTextMaxOf = (part: SessionPart, first: PartMovement): MaxUnit | null =>
  part.type === "emom" ? (first.maxUnit ?? null) : first.isBuyIn ? null : maxOf(part);

const maxOf = (part: SessionPart) => (part.type === "amrap" ? amrapPartMaxUnit(part) : null);

/** How long a movement of an EMOM lasts, "0:30"; null when every one lasts a minute, or has no duration. */
export const partTextInterval = (part: SessionPart, set: PartMovement): string | null =>
  part.type === "emom" && emomPartShowsIntervals(part) && set.intervalSeconds !== null
    ? partTextDuration(set.intervalSeconds)
    : null;

/** How an EMOM is cut, "10 × 60 s"; null when its movements say how long each lasts. */
export const partTextIntervals = (part: SessionPart): { readonly count: number; readonly seconds: number } | null =>
  part.type === "emom" && !emomPartShowsIntervals(part)
    ? { count: part.intervalCount, seconds: part.intervalSeconds }
    : null;

/**
 * The score, or null for a part without one: "5t + 12", "87 reps", "8:42", "Cap + 15 reps manquantes"; for a Force part,
 * the heaviest load of each lift, "Back squat 90 kg · Front squat 70 kg".
 */
export function partTextScore(self: PartText, part: SessionPart, movements: Movements): string | null {
  const { text } = self;
  switch (part.type) {
    case "strength":
      return partTextHeaviestLifts(self, part, movements).join(" · ");
    case "for_time":
      if (part.timeSeconds !== null) return partTextDuration(part.timeSeconds);
      if (part.outcome === null) return null;
      if (part.repsMissing !== null) {
        return text(part.repsMissing === 1 ? "Score.Capped.One" : "Score.Capped.Other", String(part.repsMissing));
      }
      // A total that nobody knows, from before ADR 0053: "Cap, 143 reps faites".
      return text(
        part.repsAtCap === 1 ? "Score.CappedDone.One" : "Score.CappedDone.Other",
        String(part.repsAtCap ?? 0),
      );
    case "emom":
      return part.totalReps === null ? null : reps(self, part.totalReps);
    case "amrap":
      if (part.rounds === null) return null;
      if (part.rounds === 0) {
        const max = amrapPartMaxUnit(part) ?? "reps";
        return max === "reps" ? reps(self, part.extraReps ?? 0) : partTextTotal(part.extraReps ?? 0, max);
      }
      return part.extraReps
        ? text("Score.Amrap.Extra", String(part.rounds), String(part.extraReps))
        : text("Score.Amrap.Rounds", String(part.rounds));
    default:
      return null;
  }
}

/** Items alike that follow one another, with how many there are. */
function grouped<T>(items: readonly T[], alike: (a: T, b: T) => boolean): readonly { count: number; item: T }[] {
  const groups: { count: number; item: T }[] = [];
  for (const item of items) {
    const last = groups.at(-1);
    if (last && alike(last.item, item)) last.count++;
    else groups.push({ count: 1, item });
  }
  return groups;
}

/**
 * A movement line: its reps when given, then its quantities, "12 Power snatch – 25 kg". Several sets group those alike
 * that follow one another: "5 · 4 · 3 Wall walk – 25 kg" when they share their quantities, else "DB bench press : 2 × 10
 * – 12,5 kg · 8 – 15 kg".
 */
export function partTextLine(self: PartText, part: SessionPart, movements: Movements, sets: PartLine): string {
  const [first] = sets;
  let name = partTextLiftName(movements, first.movementId);
  const rests = partTextRests(sets);
  if (rests !== null) return `${name} – ${rests}`;

  // "Burpee – 0:30", in an EMOM whose movements do not all last a minute.
  const lasts = partTextInterval(part, first);
  if (lasts !== null) name = `${name} – ${lasts}`;
  const max = partTextMaxOf(part, first);
  // In a WOD, the metres of a carry are said before its load.
  const carried = part.type !== "accessory" && metresChoiceOf(partTextLiftName(movements, first.movementId)) !== null;
  if (max) {
    const asked = self.text(max === "reps" ? "MaxReps.Line" : `Max.${max}.Line`);
    return `${name} – ${asked}${quantitiesOf(first, carried)}`;
  }
  const side = partTextSide(self, part, movements, sets);
  if (side !== null) name = `${name} ${side}`;

  const said = sets.map((set) => ({
    reps: set.reps,
    quantities: quantitiesOf(set, carried),
    warmup: isWarm(self, part, set),
  }));
  const groups = grouped(
    said,
    (a, b) => a.reps === b.reps && a.quantities === b.quantities && a.warmup === b.warmup,
  ).map(({ count, item }) => ({ count, ...item }));
  const [one] = groups;
  if (!one) return name;
  const isAlike = groups.every((g) => g.quantities === one.quantities && g.warmup === one.warmup);
  if (partMovementIsMaxSet(part, first)) return `${name}${isAlike ? " –" : " :"} ${maxSets(self, groups, isAlike)}`;
  const common = `${name}${one.quantities}${mark(self, one.warmup)}`;
  if (sets.length === 1) return one.reps === null ? common : `${one.reps} ${common}`;

  if (!isAlike) {
    return `${name} : ${groups.map((g) => group(g.count, g.reps, g.quantities) + mark(self, g.warmup)).join(" · ")}`;
  }
  // Without reps, the sets have nothing to say but their number: "3 × Run – 400 m".
  if (groups.length === 1 && one.reps === null) return `${one.count} × ${common}`;
  return `${groups.map((g) => group(g.count, g.reps, "")).join(" · ")} ${common}`;
}

/**
 * The durations of the sets of a rest line, equal ones that follow one another grouped: "1:00 · 1:30 · 2:00", "3 × 1:00";
 * a set without one is "—". Null when no set has a duration: the line is shown as any other.
 */
export function partTextRests(sets: PartLine): string | null {
  if (sets.every((s) => s.restSeconds === null)) return null;
  return grouped(
    sets.map((s) => s.restSeconds),
    (a, b) => a === b,
  )
    .map(({ count, item }) => (count > 1 ? `${count} × ` : "") + (item === null ? "—" : partTextDuration(item)))
    .join(" · ");
}

/**
 * The sets of a line that compare to a 1RM: those with their reps and a load that is not a pair of bells, those alike that
 * follow one another as one, "2 × 10 – 60 kg".
 */
export function partTextLoaded(
  sets: PartLine,
): readonly { readonly text: string; readonly reps: number; readonly loadKg: Decimal }[] {
  const loaded = sets.flatMap(({ reps, quantities }) => {
    const load = quantities.find((q) => q.unit === "kg" && !q.pair);
    return reps !== null && load ? [{ reps, loadKg: load.value }] : [];
  });
  return grouped(loaded, (a, b) => a.reps === b.reps && a.loadKg.equals(b.loadKg)).map(({ count, item }) => ({
    text: group(count, item.reps, ` – ${partTextQuantityText(item.loadKg, "kg")}`),
    ...item,
  }));
}

interface LineGroup {
  readonly count: number;
  readonly reps: number | null;
  readonly quantities: string;
  readonly warmup: boolean;
}

/** The sets of max reps: "3 × max reps – 20 kg" until they are done, then "12 · 9 · 8 reps – 20 kg · max". */
function maxSets(self: PartText, groups: readonly LineGroup[], isAlike: boolean): string {
  const asked = self.text("MaxReps.Line");
  const said = (reps: number | null) => (reps === null ? asked : String(reps));
  const times = (count: number) => (count > 1 ? `${count} × ` : "");
  const last = groups.at(-1);
  const loaded = isAlike && last ? last.quantities + mark(self, last.warmup) : "";
  const isDone = groups.some((g) => g.reps !== null);
  if (!isAlike) {
    const each = groups.map((g) => `${times(g.count)}${said(g.reps)}${g.quantities}${mark(self, g.warmup)}`);
    return [...each, ...(isDone ? [self.text("MaxReps.Done")] : [])].join(" · ");
  }
  if (!isDone) return `${groups.map((g) => times(g.count) + asked).join(" · ")}${loaded}`;
  const [only, ...others] = groups;
  if (others.length === 0 && only?.count === 1 && only.reps !== null) {
    return `${reps(self, only.reps)}${loaded} · ${self.text("MaxReps.Done")}`;
  }
  const counts = groups.map((g) => times(g.count) + (g.reps ?? "—")).join(" · ");
  return `${self.text("Score.Reps.Other", counts)}${loaded} · ${self.text("MaxReps.Done")}`;
}

/** "3 × 5 – 25 kg": the count when over 1, the reps ("—" when not given), then the quantities. */
function group(count: number, reps: number | null, quantities: string): string {
  const times = count > 1 ? `${count} × ` : "";
  if (reps !== null) return `${times}${reps}${quantities}`;
  // "2 × 400 m" rather than "2 × — – 400 m" for a movement counted without reps.
  return times + (quantities === "" ? "—" : quantities.slice(" – ".length));
}

function quantitiesOf(set: PartMovement, carried: boolean): string {
  const all = partMovementOrderedQuantities(set);
  const said = (quantities: typeof all) =>
    quantities.map((q) => `${q.pair ? "2×" : ""}${partTextQuantityText(q.value, q.unit)}`);
  // A time with its load: « Plank – 45 s · 10 kg », the time first.
  const load = all.filter((q) => q.unit === "kg");
  const time = all.filter((q) => q.unit === "second" || q.unit === "minute");
  if (all.length === 2 && load.length === 1 && time.length === 1) return ` – ${said([...time, ...load]).join(" · ")}`;
  const metres = all.filter((q) => q.unit === "m");
  const ordered = carried && all.length === 2 && load.length === 1 && metres.length === 1 ? [...metres, ...load] : all;
  return said(ordered)
    .map((quantity) => ` – ${quantity}`)
    .join("");
}

/** A quantity as shown: a French number with a space between thousands, then the unit, "1 000 cal/h". */
export const partTextQuantityText = (value: Decimal, unit: QuantityUnit) =>
  `${frenchNumber(value, "#,0.##")} ${quantityCode(unit)}`;

/** The sets of a lift, grouped: "3 × 5 @ 100 kg", "8 × 1, max 140 kg" when their loads differ, "8 × 1" without a load. */
export const partTextSets = (self: PartText, part: StrengthPart, liftId: string): readonly string[] =>
  partTextGroups(self, part, liftId).map((group) => {
    const percent = group.percent === null ? "" : ` · ${self.text("Set.Percent", String(group.percent))}`;
    return setGroup(self, group) + percent + mark(self, group.warmup);
  });

/** The groups behind `partTextSets`: warm-up sets are apart only when the setting is on. */
export const partTextGroups = ({ warmupEnabled, asSite }: PartText, part: StrengthPart, liftId: string) =>
  strengthPartGroupedSets(part, liftId, warmupEnabled, asSite);

function setGroup(self: PartText, { count, reps, loadKg, loads }: SetGroup): string {
  const slots = [String(count), String(reps)] as const;
  if (!loadKg) return self.text("Set.Group.Unknown", ...slots);
  return self.text(loads ? "Set.Group.Max" : "Set.Group", ...slots, partTextKilograms(self, loadKg));
}

/** One set of a group whose loads differ. */
export interface PartTextLoad {
  /** « 120 », and « 140 kg » for the max, a failed set and the last one; null when it is not noted. */
  readonly text: string | null;
  /** The heaviest that was lifted, the last of equal ones. */
  readonly isMax: boolean;
  readonly failed: boolean;
}

export function partTextLoads(self: PartText, { loads = [], loadKg: most }: SetGroup): readonly PartTextLoad[] {
  const top = loads.findLastIndex(({ loadKg, failed }) => !failed && most !== null && loadKg?.equals(most) === true);
  return loads.map(({ loadKg, failed }, at) => {
    const isMax = at === top;
    const withUnit = isMax || failed || at === loads.length - 1;
    const text = loadKg && (withUnit ? partTextKilograms(self, loadKg) : frenchNumber(loadKg, "0.##"));
    return { text, isMax, failed };
  });
}

/** « 100 · — · 140 kg · 145 kg (Échec) ». */
const loadsShared = (self: PartText, group: SetGroup) =>
  partTextLoads(self, group)
    .map(({ text, failed }) => (text ?? "—") + (failed ? ` (${self.text("Set.Failed")})` : ""))
    .join(" · ");

/** The name of a lift, or of the movement of a line. */
export const partTextLiftName = (movements: Movements, liftId: string) => movements.get(liftId)?.name ?? "";

/** A load with a decimal comma and its unit: "62,5 kg". */
export const partTextKilograms = ({ text }: PartText, load: Decimal) => text("Load", frenchNumber(load, "0.##"));

/** The score of a max of calories or metres: "87 cal", "2 450 m". */
export const partTextTotal = (count: number, unit: Exclude<MaxUnit, "reps">) =>
  partTextQuantityText(Decimal.of(count), unit);

const reps = ({ text }: PartText, count: number) =>
  text(count === 1 ? "Score.Reps.One" : "Score.Reps.Other", String(count));

/**
 * What « Copier la séance » copies, from the page of a done session (Detail.cshtml): its date and its name, then
 * `partTextShared`.
 */
export function partTextCopied(
  self: PartText,
  session: Session,
  movements: Movements,
  differences: (part: SessionPart) => readonly PrescriptionDifference[] | null,
): string {
  const parts = session.parts.toSorted((a, b) => a.position - b.position);
  const lifts = session.plannedLifts.flatMap((id) => movements.get(id)?.name ?? []);
  const names = partTextNames(self, session.plannedSkills, lifts, parts, (part) => partTextTitle(self, part));
  const title = `${sessionDateHeading(session.performedOn, self.text("List.Date"))} · ${names.join(" + ")}`;
  return partTextShared(self, title, session, movements, differences);
}
