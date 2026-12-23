import type { PrescriptionDifference } from "./benchmark-prescription";
import type { Movements } from "./movement";
import {
  type PartLine,
  type PartMovement,
  partMovementOrderedQuantities,
  type Session,
  type SessionPart,
  type StrengthPart,
  sessionPartLines,
  strengthPartLiftIds,
} from "./session";
import { trim } from "./strings";

// SessionText.cs: a session as plain text, to paste in a message. It reads nothing else of the session: no rating, note,
// place, watch data, 1RM, percentage or record.

/** The words and figures of the text, as the app writes them on the page of a session. */
export interface SessionTextWords {
  /** The head of a part, its type in capitals: "FOR TIME · cap 15′", "FRAN · Rx". */
  readonly head: (part: SessionPart) => string;
  /** The score of a part, "5t + 12"; null without one. */
  readonly score: (part: SessionPart) => string | null;
  /** "Score : 5t + 12". */
  readonly scoreLine: (score: string) => string;
  /** How an EMOM is cut, "10 × 90 s"; null when its page does not say it. */
  readonly intervals: (part: SessionPart) => string | null;
  /** The headings of the groups of lines of a part, by the index of their first line. */
  readonly headings: (part: SessionPart) => ReadonlyMap<number, string>;
  /** "3 rounds". */
  readonly rounds: (rounds: number) => string;
  /** "3 rounds :". */
  readonly heading: (heading: string) => string;
  /** A movement line, "15 Wall ball – 9 kg". */
  readonly line: (part: SessionPart, sets: PartLine) => string;
  /** The name of a lift of a Force part. */
  readonly liftName: (part: StrengthPart, liftId: string) => string;
  /** The set groups of a lift, "4 × 5 @ 90 kg". */
  readonly sets: (part: StrengthPart, liftId: string) => readonly string[];
  /** "(au lieu de Pull-up)". */
  readonly inPlaceOf: (movement: string) => string;
  /** "modifié". */
  readonly modified: string;
}

/**
 * A first line, then each part with its score, its rounds and its lines.
 *
 * `title` is the first line: the date and the title of the page of the session. `differences` gives what a part changes
 * against its benchmark version; null for any other part.
 */
export const sessionTextWrite = (
  title: string,
  session: Session,
  movements: Movements,
  differences: (part: SessionPart) => readonly PrescriptionDifference[] | null,
  words: SessionTextWords,
): string =>
  [
    title,
    ...session.parts
      .toSorted((a, b) => a.position - b.position)
      .map((part) => written(part, movements, differences(part) ?? [], words).join("\n")),
  ].join("\n\n");

function written(
  part: SessionPart,
  movements: Movements,
  differences: readonly PrescriptionDifference[],
  words: SessionTextWords,
): readonly string[] {
  const text = [differences.length > 0 ? `${words.head(part)} · ${words.modified}` : words.head(part)];
  // The score of a Force part is among its sets.
  const score = part.type === "strength" ? null : words.score(part);
  if (score !== null) text.push(words.scoreLine(score));
  const intervals = words.intervals(part);
  if (intervals !== null) text.push(intervals);

  if (part.type === "strength") {
    for (const lift of strengthPartLiftIds(part)) {
      text.push(words.liftName(part, lift), ...words.sets(part, lift).map((set) => `- ${set}`));
    }
    return text;
  }

  const description = (part.description ?? "")
    .split("\n")
    .map(trim)
    .filter((line) => line !== "");
  const lines = sessionPartLines(part).filter(([first]) => movements.has(first.movementId));
  const blocks = part.blockRounds !== null;
  // A Renfo done several times without blocks says its rounds as blocks do.
  if (part.type === "accessory" && !blocks && part.times > 1) text.push(words.heading(words.rounds(part.times)));
  const reps = ladder(part, lines);
  if (reps !== null) text.push(words.heading(reps));
  const headings = words.headings(part);
  if (headings.size === 0 || blocks) text.push(...description);

  for (const [at, sets] of lines.entries()) {
    const heading = headings.get(at);
    if (heading !== undefined) {
      text.push(words.heading(heading));
      // After a buy-in, the text of the part is that of its rounds.
      if (at > 0 && !blocks) text.push(...description);
    }
    const line = reps === null ? words.line(part, sets) : withoutReps(words.line(part, [sets[0]]), sets[0]);
    const replaced = differences.flatMap((d) =>
      d.line === at && d.change === "movement" && d.movement !== null ? [words.inPlaceOf(d.movement)] : [],
    );
    text.push(["-", line, ...replaced].join(" "));
  }
  return text;
}

/**
 * "21-15-9", when every line of a For Time goes through the same changing reps with its own quantities unchanged: said
 * once above the lines. Null otherwise.
 */
function ladder(part: SessionPart, lines: readonly PartLine[]): string | null {
  const [line] = lines;
  if (part.type !== "for_time" || part.blockRounds !== null || !line || lines.some(([first]) => first.isBuyIn)) {
    return null;
  }
  const reps = line.map((set) => set.reps);
  if (reps.includes(null) || new Set(reps).size < 2) return null;
  const same = lines.every(
    (sets) =>
      sets.length === reps.length &&
      sets.every((set, i) => set.reps === reps[i]) &&
      sets.every((set) => sameQuantities(set, sets[0])),
  );
  return same ? reps.join("-") : null;
}

function sameQuantities(a: PartMovement, b: PartMovement): boolean {
  const others = partMovementOrderedQuantities(b);
  const own = partMovementOrderedQuantities(a);
  return (
    own.length === others.length &&
    own.every((q, i) => {
      const other = others[i];
      return other !== undefined && q.unit === other.unit && q.value.equals(other.value) && q.pair === other.pair;
    })
  );
}

const withoutReps = (line: string, { reps }: PartMovement) =>
  line.startsWith(`${reps} `) ? line.slice(line.indexOf(" ") + 1) : line;
