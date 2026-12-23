import type { PrescriptionDifference } from "../../src/rules/benchmark-prescription";
import { type Session, sessionPartBlocks, sessionPartLines, strengthPartSetsOf } from "../../src/rules/session";
import { type SessionTextWords, sessionTextWrite } from "../../src/rules/session-text";
import { compare } from "../comparison/compare";
import { movements } from "../comparison/made-up";

interface Input {
  session: Session;
  differences: PrescriptionDifference[] | null;
  namesOnly: boolean;
}

compare("session-texts", ({ session, differences, namesOnly }: Input) =>
  sessionTextWrite("Le titre", session, movements, () => differences, words(namesOnly)),
);

const nameOf = (id: string) => movements.get(id)?.name ?? "";

/** The made-up words of SessionTexts.cs. */
const words = (namesOnly: boolean): SessionTextWords => ({
  head: (part) => `PARTIE ${part.position}`,
  score: (part) => (["accessory", "free_form", "rest"].includes(part.type) ? null : `de ${part.position}`),
  scoreLine: (score) => `Score ${score}`,
  intervals: (part) => (part.type === "emom" ? `${part.intervalCount} × ${part.intervalSeconds}` : null),
  headings: (part) => {
    const headings = new Map<number, string>();
    if (part.blockRounds) {
      let line = 0;
      for (const block of sessionPartBlocks(part)) {
        headings.set(line, `${block.rounds} tours`);
        line += block.lines.length;
      }
      return headings;
    }
    const buyIn = sessionPartLines(part).filter(([first]) => first.isBuyIn).length;
    return buyIn > 0 ? headings.set(0, "D’abord").set(buyIn, "Ensuite") : headings;
  },
  rounds: (rounds) => `${rounds} fois`,
  heading: (heading) => `${heading} :`,
  line: (_, sets) => (namesOnly ? "" : sets.map((s) => `${s.reps ?? "sans"} `).join("")) + nameOf(sets[0].movementId),
  liftName: (_, lift) => nameOf(lift),
  sets: (part, lift) => strengthPartSetsOf(part, lift).map((s) => `${s.reps} reps`),
  inPlaceOf: (movement) => `(et non ${movement})`,
  modified: "changé",
});
