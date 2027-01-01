import type { StepsBlock, StepsLine, StepsPart, StepsSetLine } from "./session-steps";
import { stepsInBlocks, stepsIsMax, stepsSoleRounds, stepsTopLoad } from "./steps-rules";
import { type StepsText, stepsLineSaid, stepsMaxSaid, stepsTimeSaid, stepsTypeName } from "./steps-text";

// wwwroot/assets/steps-edit.js, `bodyOf`: what a part of a session being corrected says on its card.

export type StepsCardKey =
  | "BuyIn"
  | "BuyIn.Then"
  | "Run.Wod.Lines.AmrapPart"
  | "Block.Then"
  | "Edit.Every.Said"
  | "Load"
  | "Set.Group"
  | "Set.Group.Max"
  | "Set.Group.Unknown"
  | "Set.Percent";

export interface StepsCardText extends StepsText {
  readonly card: (key: StepsCardKey, ...slots: string[]) => string;
}

export interface StepsCardLine {
  /** The movement, which draws its figure. */
  readonly figure: string;
  /** « 15 Wall ball – 9 kg ». */
  readonly said: string;
}

export type StepsCardBlock =
  /** « 4 intervalles de 2:30 », or the words kept with a part. */
  | { readonly kind: "note"; readonly text: string; readonly numbers?: boolean }
  /** A part in words. */
  | { readonly kind: "text"; readonly text: string }
  | { readonly kind: "lines"; readonly title: string | null; readonly lines: readonly StepsCardLine[] }
  | {
      readonly kind: "lift";
      readonly lift: NonNullable<StepsBlock["lift"]>;
      /** « 4 × 5 @ 100 kg · 75 % ». */
      readonly sets: readonly string[];
    };

const unbroken = (words: string) => words.replace(/(\d) (?=[a-z×])/g, "$1\u00a0").replace(/× (?=\d)/g, "×\u00a0");

const clock = (seconds: number) => `${Math.trunc(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;

function lineSaid(part: StepsPart, line: StepsLine, words: StepsCardText): string {
  const name = line.rests ? stepsTypeName("rest", words) : line.name;
  if (line.rests || line.rows || Number(line.series) > 1) {
    const said = stepsLineSaid(part, line, words, false, part.attempt !== null);
    return unbroken([name, said].filter(Boolean).join(" – "));
  }
  const { count, n, max, load, value, pair, kg, kgPair } = line;
  const perSide = part.type === "accessory" ? words.side(line.name) : null;
  const side = perSide === "arm" ? words.text("Side.arm") : perSide === "leg" ? words.text("Side.leg") : "";
  const first =
    max && count !== "s"
      ? `${stepsMaxSaid(line, words)} ${line.name}`
      : count === "reps"
        ? [n, line.name, side].filter(Boolean).join(" ")
        : `${line.name} – ${count === "s" ? stepsTimeSaid(line, words, " – ") : `${n} ${count}`}`;
  const loaded = load && value ? `${value} ${load === "box" ? "cm" : "kg"}${pair ? " ×2" : ""}` : "";
  const held = count === "s" && kg ? `${kg} kg${kgPair ? " ×2" : ""}` : "";
  return unbroken([first, loaded, held].filter(Boolean).join(" – "));
}

function listed(
  part: StepsPart,
  title: string | null,
  lines: readonly (StepsLine | StepsSetLine)[],
  words: StepsCardText,
): StepsCardBlock {
  return {
    kind: "lines",
    title,
    lines: (lines as readonly StepsLine[]).map((line) => ({
      figure: line.name,
      said: lineSaid(part, line, words),
    })),
  };
}

const roundsSaid = (block: StepsBlock, words: StepsCardText) => {
  const rounds = /^[0-9]+$/.test(block.rounds) && Number(block.rounds) >= 1 ? Number(block.rounds) : 1;
  return words.text(rounds === 1 ? "Block.Rounds.One" : "Block.Rounds.Other", String(rounds));
};

function movesOf(part: StepsPart, words: StepsCardText): readonly StepsCardBlock[] {
  if (part.type === "rest") return [];
  if (part.type === "free_form") return [{ kind: "text", text: part.text }];
  if (part.type === "strength") {
    return part.blocks.flatMap((block) => {
      if (!block.lift) return [];
      const sets = (block.lines as readonly StepsSetLine[]).map((line) => {
        const load = stepsTopLoad(line);
        const group = load
          ? words.card(line.loads ? "Set.Group.Max" : "Set.Group", line.sets, line.reps, words.card("Load", load))
          : words.card("Set.Group.Unknown", line.sets, line.reps);
        const asked = line.pct ? ` · ${words.card("Set.Percent", line.pct)}` : "";
        const warm = line.warm && words.warmupEnabled ? ` ${words.text("Set.Warmup")}` : "";
        return `${group}${asked}${warm}`;
      });
      return [{ kind: "lift" as const, lift: block.lift, sets }];
    });
  }
  if (stepsInBlocks(part)) {
    const blocks = part.blocks.filter((block) => block.lines.length > 0);
    const plain =
      blocks.length === 1 &&
      (Number(blocks[0]?.rounds) === 1 || (part.type === "accessory" && stepsSoleRounds(part) > 1));
    return blocks.map((block, at) => {
      const said = plain ? null : roundsSaid(block, words);
      return listed(part, said === null || at === 0 ? said : words.card("Block.Then", said), block.lines, words);
    });
  }
  const buyIn = part.withBuyIn ? part.buyIn : [];
  if (buyIn.length + part.lines.length === 0) return [];
  if (buyIn.length === 0) return [listed(part, null, part.lines, words)];
  return [
    listed(part, words.card("BuyIn"), buyIn, words),
    listed(part, words.card(stepsIsMax(part) ? "BuyIn.Then" : "Run.Wod.Lines.AmrapPart"), part.lines, words),
  ];
}

export function stepsCardOf(part: StepsPart, words: StepsCardText): readonly StepsCardBlock[] {
  const every: readonly StepsCardBlock[] = part.every
    ? [{ kind: "note", text: words.card("Edit.Every.Said", part.count, clock(Number(part.every))), numbers: true }]
    : [];
  const kept = part.words?.trim();
  return [...every, ...movesOf(part, words), ...(kept ? [{ kind: "note" as const, text: kept }] : [])];
}
