import type { BookedClass } from "./bookings";
import { forceTypingOf } from "./force-typing";
import type { MovementAliases } from "./movement-aliases";
import { type MovementChoices, movementChoicesFind, movementMatcherFind } from "./movement-choices";
import { NEW_MOVEMENT_PREFIX } from "./new-session";
import { PART_FORM_TYPES } from "./session-form";
import type { StepsBlock, StepsLift, StepsLine, StepsPart, StepsSetLine } from "./session-steps";
import { newStepsEntry, STEPS, type StepsEntry, type StepsPlace, type StepsProposal, stepsArrive } from "./steps-flow";
import { newStepsPart } from "./steps-rules";

// `read` and `take` of steps.js: an entry left before it was saved, as it is taken up again. Another version of the app
// may have written it, and the movements may have changed since.

type Loose = Readonly<Record<string, unknown>>;

const isLoose = (value: unknown): value is Loose =>
  typeof value === "object" && value !== null && !Array.isArray(value);
const listOf = (value: unknown): readonly Loose[] => (Array.isArray(value) ? value.filter(isLoose) : []);

/** What is kept of an object: a value of another kind than the one expected is not. Null stands for a text or a yes or no. */
function fit<T extends object>(start: T, given: Loose): T {
  const kept = Object.entries(start).map(([key, value]) => {
    const now = given[key];
    const fits =
      value === null
        ? now === null || Array.isArray(now) || ["string", "boolean"].includes(typeof now)
        : typeof now === typeof value && Array.isArray(now) === Array.isArray(value) && now !== null;
    return [key, fits ? now : value];
  });
  return Object.fromEntries(kept) as T;
}

const textsOf = (value: unknown): readonly string[] =>
  Array.isArray(value) ? value.map((each) => (typeof each === "string" ? each : "")) : [];

const picksOf = (given: readonly unknown[]) =>
  given.flatMap((each) =>
    isLoose(each) && typeof each.movementId === "string" && typeof each.reps === "number"
      ? [{ movementId: each.movementId, reps: each.reps }]
      : [],
  );

/** What a proposed session was made from; null for what is not that. */
function proposalOf(given: unknown): StepsProposal | null {
  if (!isLoose(given) || !isLoose(given.types) || !isLoose(given.summary) || typeof given.day !== "string") return null;
  return {
    skills: textsOf(given.skills),
    types: Object.fromEntries(Object.entries(given.types).map(([skill, type]) => [skill, String(type)])),
    lifts: textsOf(given.lifts),
    ...(Array.isArray(given.picks) && { picks: picksOf(given.picks) }),
    area: typeof given.area === "string" ? given.area : null,
    day: given.day,
    summary: fit({ minutes: 0, warmupMinutes: 0, movements: 0 }, given.summary),
  };
}

/** The class it is for; null for what is not one. */
function bookedOf(given: unknown): BookedClass | null {
  if (!isLoose(given)) return null;
  const { name, day, startsAt, endsAt } = given;
  if (typeof name !== "string" || typeof day !== "string") return null;
  return typeof startsAt === "string" && typeof endsAt === "string" ? { name, day, startsAt, endsAt } : null;
}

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

/** A line of sets, with a load for each when they differ, and what was being typed of them. */
function setsOf(given: Loose): StepsSetLine {
  const { typing } = given;
  return {
    ...fit(SET_LINE, given),
    ...(Array.isArray(given.loads) && { loads: textsOf(given.loads) }),
    ...(isLoose(typing) && {
      typing: {
        ...fit(forceTypingOf([]), { ...typing, at: null }),
        by: typing.by === "percent" ? "percent" : "kg",
        at: indexOf(typing.at) ?? null,
        loads: textsOf(typing.loads),
      },
    }),
  };
}

const LIFT: StepsLift = { id: "", name: "", figure: "", max: "", estimated: false };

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
    const whole = fit(LINE, given);
    const cols = whole.cols && textsOf(whole.cols);
    return {
      ...whole,
      ...named(whole.id, whole.name),
      cols,
      // A set has a number for each of the columns.
      rows:
        cols && whole.rows
          ? listOf(whole.rows).map((row) => {
              const [v, was] = [textsOf(row.v), textsOf(row.was)];
              return {
                v: cols.map((_, c) => v[c] ?? ""),
                // One that was not saved yet has none.
                was: was.length === 0 ? [] : cols.map((_, c) => was[c] ?? ""),
                pair: row.pair === true,
                warm: row.warm === true,
              };
            })
          : null,
      rests: whole.rests && textsOf(whole.rests),
      ...(given.proposed === true && { proposed: true as const }),
      ...(isLoose(given.why) && { why: { text: String(given.why.text), of: String(given.why.of) } }),
    };
  };
  const lineOrSets = (given: Loose) => ("sets" in given ? setsOf(given) : line(given));
  const block = (given: Loose): StepsBlock => {
    const lift = isLoose(given.lift) ? fit(LIFT, given.lift) : null;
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
    const before = isLoose(given.before) ? given.before : {};
    return [
      {
        ...fit(start, given),
        type,
        ...(typeof given.setRest === "string" && { setRest: given.setRest }),
        buyIn: listOf(given.buyIn).map(line),
        lines: listOf(given.lines).map(line),
        blocks: blocks.length > 0 ? blocks : start.blocks,
        ...(isLoose(before.block) &&
          isLoose(before.made) && { before: { block: block(before.block), made: block(before.made) } }),
        score: isLoose(given.score) ? fit(start.score, given.score) : start.score,
        // A part of a correction keeps what it was read from (steps-correct.ts).
        ...(isLoose(given.origin) && { origin: given.origin }),
        ...(isLoose(given.proposed) && {
          proposed: { shape: String(given.proposed.shape), drawn: textsOf(given.proposed.drawn) },
        }),
      },
    ];
  };

  const place = (given: Loose): StepsPlace => {
    const movement = typeof given.movement === "string" ? given.movement : undefined;
    const gone =
      movement !== undefined && !movement.startsWith(NEW_MOVEMENT_PREFIX) && !movementChoicesFind(choices, movement);
    return {
      ...given,
      step: gone ? "moves" : (STEPS.find((step) => step === given.step) ?? "type"),
      part: indexOf(given.part) ?? 0,
      block: indexOf(given.block),
      line: indexOf(given.line),
      movement: gone ? undefined : movement,
    };
  };

  const start = newStepsEntry(kept.renfo === true);
  const rpe = indexOf(kept.rpe) ?? 0;
  const entry: StepsEntry = {
    ...fit(start, kept),
    parts: listOf(kept.parts).flatMap(part),
    rpe: rpe >= 1 && rpe <= 10 ? rpe : null,
    at: place(kept.at),
    typed: null,
    proposal: proposalOf(kept.proposal),
    booked: bookedOf(kept.booked),
  };
  const typed = isLoose(kept.typed) && isLoose(kept.typed.line) && isLoose(kept.typed.at) ? kept.typed : null;
  if (!typed) return stepsArrive(entry, entry.at);
  const typing = { at: place(typed.at as Loose), line: lineOrSets(typed.line as Loose) };
  const arrived = stepsArrive({ ...entry, typed: typing }, entry.at);
  // A line that was being corrected is still being corrected.
  return JSON.stringify(arrived.at) === JSON.stringify(typing.at) ? { ...arrived, typed: typing } : arrived;
}

/** A place in a list; undefined for anything else. */
const indexOf = (value: unknown) => (Number.isInteger(value) && Number(value) >= 0 ? Number(value) : undefined);
