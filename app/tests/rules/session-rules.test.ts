import { describe, expect, it } from "vitest";
import { type BenchmarkLevel, benchmarkCatalogueFind } from "../../src/rules/benchmark-catalogue";
import type { Session, SessionPart } from "../../src/rules/session";
import type { SessionInputValid } from "../../src/rules/session-input";
import {
  newAmrapPart,
  sessionComplete,
  sessionCreate,
  sessionDropTypedDuration,
  sessionMarkPart,
  sessionPartKeepMarks,
  sessionPartMarkAttempt,
  sessionPartTakeScore,
  sessionPlanFor,
  sessionPlanForLifts,
  sessionRate,
  sessionReminderDue,
  sessionReplace,
  sessionReplacePartsWith,
  sessionTimeRun,
  sessionTypeDuration,
} from "../../src/rules/session-rules";
import { skillCatalogueGet } from "../../src/rules/skill-catalogue";
import { compare } from "../comparison/compare";
import { benchmarkCatalogue, movements, newId, sessions, skillCatalogue } from "../comparison/made-up";

type Change =
  | { rule: "timeRun" | "typeDuration"; seconds: number }
  | { rule: "dropTypedDuration" }
  | { rule: "rate"; rpe: number | null }
  | { rule: "markPart"; position: number; benchmark: string | null; version: BenchmarkLevel }
  | { rule: "planFor"; skills: string[]; area: string | null }
  | { rule: "planForLifts"; lifts: string[]; area: string | null };

type Input =
  | { session: Session; by: Change; now: string }
  | { session: Session; start: string; now: string }
  | { part: SessionPart; plan: SessionPart }
  | { session: Session; scores: SessionPart[]; now: string; held: Record<string, number> }
  | {
      session: Session;
      input: SessionInputValid;
      now: string;
      held: Record<string, number> | null;
    }
  | { input: SessionInputValid; now: string }
  | { rounds: number | null; extraReps: number | null; lastRound: number[] | null };

const byStep = (held: Record<string, number>) =>
  new Map(Object.entries(held).map(([step, seconds]) => [Number(step), seconds]));

function changed(session: Session, by: Change, now: string): Session | null {
  switch (by.rule) {
    case "timeRun":
      return sessionTimeRun(session, by.seconds, now);
    case "typeDuration":
      return sessionTypeDuration(session, by.seconds, now);
    case "dropTypedDuration":
      return sessionDropTypedDuration(session, now);
    case "rate":
      return sessionRate(session, by.rpe, now);
    case "markPart": {
      const benchmark = benchmarkCatalogueFind(benchmarkCatalogue, by.benchmark);
      return sessionMarkPart(session, by.position, benchmark, by.version, now);
    }
    case "planFor":
      return sessionPlanFor(
        session,
        by.skills.map((key) => skillCatalogueGet(skillCatalogue, key)),
        by.area,
      );
    case "planForLifts":
      return sessionPlanForLifts(session, by.lifts, by.area);
  }
}

compare("session-changes", (input: Input) => {
  if ("by" in input) return { changed: changed(input.session, input.by, input.now) };
  if ("start" in input) return { due: sessionReminderDue(input.session, input.start, input.now) };
  if ("plan" in input) return sessionPartKeepMarks(input.part, input.plan);
  if ("scores" in input) {
    // The run ended after the day of the plan, at 18:10.
    const parts = input.session.parts.map((part, i) => {
      const score = input.scores[i];
      return score ? sessionPartTakeScore(part, score) : part;
    });
    const held = byStep(input.held);
    return sessionComplete({ ...input.session, parts }, "2026-12-11", "18:10:00", input.now, held, movements, newId);
  }
  if ("rounds" in input) {
    const part = newAmrapPart("Texte", 600, input.rounds, input.extraReps, input.lastRound, newId);
    // In the C# a part has no id before it is in a session.
    return { ...part, id: null };
  }
  if (!("session" in input)) return sessionCreate(input.input, input.now, newId);
  const { session, input: valid, now, held } = input;
  return sessionReplace(session, valid, now, held && byStep(held), movements, newId);
});

describe("What the C# keeps to itself or answers by an exception", () => {
  const session = sessions.get("Every type of part") as Session;

  it("gives one part a new place, and leaves the time of the last change", () => {
    const part = session.parts[3] as SessionPart;
    const replaced = sessionReplacePartsWith(session, part, () => "new");
    expect(replaced).toStrictEqual({ ...session, parts: [{ ...part, id: "new", position: 0 }] });
  });

  it("refuses the mark of a benchmark of another type, and the score of another type", () => {
    const [words, force] = session.parts as [SessionPart, SessionPart];
    const fran = benchmarkCatalogueFind(benchmarkCatalogue, "fran");
    if (!fran) throw new Error("fran");
    expect(() => sessionPartMarkAttempt(words, fran, "rx")).toThrow(RangeError);
    expect(() => sessionPartTakeScore(words, force)).toThrow(RangeError);
  });
});
