import type { PrescriptionDifference } from "./benchmark-prescription";
import type { Movements } from "./movement";
import {
  type PartText,
  type PartTextLoad,
  partTextBenchmarkOf,
  partTextGroups,
  partTextHeadings,
  partTextLiftName,
  partTextLine,
  partTextLoaded,
  partTextLoads,
  partTextSets,
} from "./part-text";
import { type PartTextMarkedLine, partTextMarkedLine } from "./part-text-differences";
import {
  type PartLine,
  type SessionPart,
  type StrengthPart,
  sessionPartLines,
  strengthPartLiftIds,
  strengthPartSetsOf,
} from "./session";
import type { LiftMaxView } from "./session-maxes";
import { type SetEffortView, setEffortViewOf } from "./set-effort-view";
import { trim } from "./strings";

// _CardPart.cshtml: what the page of a session shows of a part, under its title.

/** Some sets alike, on a line. */
export interface SessionPartSet {
  /** « 3 × 5 @ 100 kg ». */
  readonly text: string;
  readonly isPr: boolean;
  readonly failed: boolean;
  /** Null without a 1RM or a load, and for a failed set: nothing was lifted. */
  readonly effort: SetEffortView | null;
  /** Each load in order, when they differ. */
  readonly loads?: readonly PartTextLoad[];
}

export interface SessionPartLift {
  readonly liftId: string;
  readonly name: string;
  readonly max: LiftMaxView | null;
  readonly sets: readonly SessionPartSet[];
}

export interface SessionPartLine {
  readonly movement: string;
  readonly line: PartTextMarkedLine;
  readonly isPr: boolean;
  /** Its loaded sets against the 1RM of its lift; null without one of the two. */
  readonly efforts: { readonly max: LiftMaxView; readonly sets: readonly SessionPartSet[] } | null;
}

/** Lines under a heading of their own, « 3 rounds »; the first ones may have none. */
export interface SessionPartGroup {
  readonly heading: string | null;
  /** What was written in words, before the lines. */
  readonly written: readonly string[];
  readonly lines: readonly SessionPartLine[];
}

export interface SessionPartView {
  /** Of a Force part; none for the others. */
  readonly lifts: readonly SessionPartLift[];
  /** What was written in words, apart from the groups. */
  readonly written: readonly string[];
  readonly groups: readonly SessionPartGroup[];
  /** The movements of its benchmark that it has not, after the last line. */
  readonly removed: readonly string[];
}

/** What a part shows of its text: each line without its spaces, the blank ones left out. */
export const sessionPartWritten = (part: SessionPart): readonly string[] =>
  (part.description ?? "")
    .split("\n")
    .map(trim)
    .filter((line) => line !== "");

/** `maxes`, `prSets` and `differences` are those of its session (`SessionRow`). */
export function sessionPartViewOf(
  self: PartText,
  part: SessionPart,
  movements: Movements,
  maxes: Readonly<Record<string, LiftMaxView>>,
  prSets: ReadonlySet<string>,
  differences: readonly PrescriptionDifference[] | null,
): SessionPartView {
  const maxOf = (id: string) => (Object.hasOwn(maxes, id) ? (maxes[id] ?? null) : null);
  if (part.type === "strength") {
    const lifts = strengthPartLiftIds(part).map((id) => liftOf(self, part, id, movements, maxOf(id), prSets));
    return { lifts, written: [], groups: [], removed: [] };
  }

  const written = sessionPartWritten(part);
  const lines = sessionPartLines(part).filter(([first]) => movements.has(first.movementId));
  if (written.length + lines.length === 0) return { lifts: [], written: [], groups: [], removed: [] };

  const version = partTextBenchmarkOf(self, part)?.version ?? null;
  const shown = lines.map((sets, at): SessionPartLine => {
    const line = partTextLine(self, part, movements, sets);
    const own = differences !== null && version !== null ? differences.filter((d) => d.line === at) : [];
    const marked = partTextMarkedLine(line, sets, movements, own, version?.lines[at] ?? null);
    return lineOf(sets, marked, movements, maxOf(sets[0].movementId), prSets);
  });

  // The buy-in of an AMRAP is apart from its rounds, and each block has its own.
  const headings = partTextHeadings(self, part);
  const blocks = part.blockRounds !== null;
  const starts = [0, ...[...headings.keys()].filter((at) => at > 0 && at < lines.length).sort((a, b) => a - b)];
  return {
    lifts: [],
    written: blocks ? written : [],
    groups: starts.map((from, i) => ({
      heading: headings.get(from) ?? null,
      // After a buy-in, the text of the part is that of its rounds.
      written: !blocks && (from > 0 || headings.size === 0) ? written : [],
      lines: shown.slice(from, starts[i + 1]),
    })),
    removed: (differences ?? []).filter((d) => d.change === "lineRemoved").map((d) => d.movement ?? ""),
  };
}

function liftOf(
  self: PartText,
  part: StrengthPart,
  liftId: string,
  movements: Movements,
  max: LiftMaxView | null,
  prSets: ReadonlySet<string>,
): SessionPartLift {
  const texts = partTextSets(self, part, liftId);
  const ordered = strengthPartSetsOf(part, liftId);
  let first = 0;
  const sets = partTextGroups(self, part, liftId).map((group, i) => {
    const { count, reps, loadKg, loads } = group;
    // Told beside the load of each set that failed.
    const failed = group.failed && !loads;
    const alike = ordered.slice(first, first + count);
    first += count;
    return {
      text: texts[i] ?? "",
      isPr: alike.some((set) => prSets.has(set.id)),
      failed,
      effort: max === null || failed || !loadKg ? null : setEffortViewOf(reps, loadKg, max.max.loadKg),
      ...(loads && { loads: partTextLoads(self, group) }),
    };
  });
  return { liftId, name: partTextLiftName(movements, liftId), max, sets };
}

function lineOf(
  sets: PartLine,
  line: PartTextMarkedLine,
  movements: Movements,
  max: LiftMaxView | null,
  prSets: ReadonlySet<string>,
): SessionPartLine {
  // The sets recorded as a PR, by their reps and load. A pair of bells is not a load to compare.
  const records = sets.flatMap(({ id, reps, quantities }) => {
    const load = quantities.find((q) => q.unit === "kg" && !q.pair);
    return prSets.has(id) && reps !== null && load ? [{ reps, loadKg: load.value }] : [];
  });
  const loaded = max === null ? [] : partTextLoaded(sets);
  return {
    movement: partTextLiftName(movements, sets[0].movementId),
    line,
    isPr: records.length > 0,
    efforts:
      max === null || loaded.length === 0
        ? null
        : {
            max,
            sets: loaded.map(({ text, reps, loadKg }) => ({
              text,
              isPr: records.some((r) => r.reps === reps && r.loadKg.equals(loadKg)),
              failed: false,
              effort: setEffortViewOf(reps, loadKg, max.max.loadKg),
            })),
          },
  };
}
