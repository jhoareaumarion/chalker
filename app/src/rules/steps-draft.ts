import type { MovementAliases } from "./movement-aliases";
import { type MovementChoices, movementChoicesFind, movementMatcherFind } from "./movement-choices";
import { NEW_MOVEMENT_PREFIX } from "./new-session";
import { PART_FORM_TYPES } from "./session-form";
import type { StepsBlock, StepsLine, StepsPart, StepsSetLine } from "./session-steps";
import { newStepsEntry, type StepsEntry, stepsArrive } from "./steps-flow";
import { newStepsPart } from "./steps-rules";

// `read` and `take` of steps.js: an entry left before it was saved, as it is taken up again. Another version of the app
// may have written it, and the movements may have changed since.

type Loose = Readonly<Record<string, unknown>>;

const isLoose = (value: unknown): value is Loose =>
  typeof value === "object" && value !== null && !Array.isArray(value);
const listOf = (value: unknown): readonly Loose[] => (Array.isArray(value) ? value.filter(isLoose) : []);

/** What a line has when the version that wrote it did not know of it. */
const LINE: StepsLine = {
  id: "",
  name: "",
  figure: "",
  count: "reps",
  countedIn: "reps",
  takesReps: true,
  machine: false,
  n: "10",
  seconds: "60",
  load: "",
  value: "",
  pair: false,
  kg: "",
  kgPair: false,
  done: "",
  max: false,
  series: "1",
  cols: null,
  rows: null,
  rests: null,
  warmSets: false,
  slot: null,
  hold: false,
};

const SET_LINE: StepsSetLine = {
  sets: "1",
  reps: "1",
  pct: "",
  load: "",
  failed: false,
  reserve: null,
  warm: false,
};

/** The entry of a draft; null for a text that is not one. */
export function stepsEntryRead(content: string, choices: MovementChoices, aliases: MovementAliases): StepsEntry | null {
  let kept: unknown;
  try {
    kept = JSON.parse(content);
  } catch {
    return null;
  }
  if (!isLoose(kept) || !Array.isArray(kept.parts) || !isLoose(kept.at)) return null;

  /** A movement that is gone: the one its name stands for now, or a new one of this name. */
  const named = (id: string, name: string) => {
    if (id.startsWith(NEW_MOVEMENT_PREFIX) || movementChoicesFind(choices, id)) return { id, name };
    const now = movementMatcherFind(name, choices, aliases);
    return now ? { id: now.id, name: now.name } : { id: `${NEW_MOVEMENT_PREFIX}${name}`, name };
  };
  const line = (given: Loose): StepsLine => {
    const whole = { ...LINE, ...given } as StepsLine;
    return { ...whole, ...named(whole.id, whole.name) };
  };
  const lineOrSets = (given: Loose) => ("sets" in given ? ({ ...SET_LINE, ...given } as StepsSetLine) : line(given));
  const block = (given: Loose): StepsBlock => {
    const lift = isLoose(given.lift) ? (given.lift as unknown as NonNullable<StepsBlock["lift"]>) : null;
    const now = lift && movementChoicesFind(choices, named(lift.id, lift.name).id);
    return {
      rounds: String(given.rounds ?? "1"),
      lift: lift && now?.isLift ? { ...lift, id: now.id, name: now.name } : null,
      lines: listOf(given.lines).map(lineOrSets),
    };
  };
  const part = (given: Loose): StepsPart[] => {
    const type = PART_FORM_TYPES.find((each) => each === given.type);
    if (!type) return [];
    const start = newStepsPart(type);
    const blocks = listOf(given.blocks).map(block);
    return [
      {
        ...start,
        ...given,
        type,
        buyIn: listOf(given.buyIn).map(line),
        lines: listOf(given.lines).map(line),
        blocks: blocks.length > 0 ? blocks : start.blocks,
        score: { ...start.score, ...(isLoose(given.score) && given.score) },
      },
    ];
  };

  const start = newStepsEntry(kept.renfo === true);
  const entry = { ...start, ...kept, parts: listOf(kept.parts).flatMap(part) } as StepsEntry;
  const typed = isLoose(kept.typed) && isLoose(kept.typed.line) && isLoose(kept.typed.at) ? kept.typed : null;
  return stepsArrive(
    { ...entry, typed: typed && ({ at: typed.at, line: lineOrSets(typed.line as Loose) } as StepsEntry["typed"]) },
    entry.at,
  );
}
