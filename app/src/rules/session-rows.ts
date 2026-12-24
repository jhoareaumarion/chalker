import type { BenchmarkCatalogue } from "./benchmark-catalogue";
import type { PrescriptionDifference } from "./benchmark-prescription";
import { sessionModifications } from "./benchmark-prescription-rules";
import { addDays, type Day } from "./days";
import { frenchDay } from "./french";
import type { Movement, Movements } from "./movement";
import type { MovementCatalogue } from "./movement-catalogue";
import { type PartText, partTextHeaviestLifts, partTextNames, partTextScore, partTextTitle } from "./part-text";
import type { RepMaxRecord } from "./rep-max-record";
import type { Session, SessionPart } from "./session";
import { sessionDateHeading } from "./session-date";
import { type CountedDuration, sessionLoadCounted, sessionLoadOf } from "./session-load";
import { type LiftMaxView, sessionMaxesOf, sessionMaxesPrSets } from "./session-maxes";
import type { Sex } from "./sex";
import type { Workout } from "./workout";

// Pages/Sessions/Index.cshtml.cs and _ScoreBand.cshtml: what a card and the page show of a session.

export interface SessionRow {
  readonly session: Session;
  /** In order. */
  readonly parts: readonly SessionPart[];
  /** The 1RM of its lifts on its day, by lift. */
  readonly maxes: Readonly<Record<string, LiftMaxView>>;
  /** The sets to mark as a PR; none in a plan. */
  readonly prSets: ReadonlySet<string>;
  /** What each attempt of a benchmark changes, by the id of the part. */
  readonly differences: Readonly<Record<string, readonly PrescriptionDifference[]>>;
  /** The workout linked to it; none for a plan. */
  readonly watch: Workout | null;
}

/** What the rows are worked out from, beside the sessions. */
export interface SessionRowData {
  readonly movements: Movements;
  readonly records: readonly RepMaxRecord[];
  readonly catalogue: MovementCatalogue;
  readonly benchmarks: BenchmarkCatalogue;
  /** The athlete's current choice: the loads of a benchmark are compared with it at each view. */
  readonly sex: Sex | null;
  /** The workouts linked to these sessions. */
  readonly workouts: readonly Workout[];
}

/** `IndexModel.Of`, but for the muscles, which only the page of a session shows (`sessionMapOf`). */
export function sessionRowsOf(sessions: readonly Session[], data: SessionRowData): readonly SessionRow[] {
  const { movements, records, catalogue, benchmarks, sex, workouts } = data;
  const lifts: readonly Movement[] = [...movements.values()].filter((m) => m.isLift);
  const maxes = { records, lifts, catalogue };
  const linked = new Map(workouts.flatMap((w) => (w.sessionId === null ? [] : [[w.sessionId, w]])));
  return sessions.map((session) => ({
    session,
    parts: session.parts.toSorted((a, b) => a.position - b.position),
    maxes: sessionMaxesOf(maxes, session.parts, movements, session.performedOn),
    prSets: session.isPlanned ? new Set<string>() : sessionMaxesPrSets(maxes, session),
    differences: sessionModifications(benchmarks, session, movements, sex),
    watch: session.isPlanned ? null : (linked.get(session.id) ?? null),
  }));
}

/** What a part changes against its version of a benchmark; null for one that is not an attempt. */
export const sessionRowDifferencesOf = ({ differences }: SessionRow, part: SessionPart) =>
  Object.hasOwn(differences, part.id) ? (differences[part.id] ?? null) : null;

/** An attempt of a benchmark in this session is modified. */
export const sessionRowIsModified = ({ differences }: SessionRow): boolean =>
  Object.values(differences).some((of) => of.length > 0);

/** A session of today or of the day before, done and not rated, asks for its rating. */
export const sessionRowAsksRating = ({ session: { isPlanned, rpe, performedOn } }: SessionRow, today: Day): boolean =>
  !isPlanned && rpe === null && performedOn <= today && performedOn >= addDays(today, -1);

/** A plan whose day has come: it can be run, or marked as done. */
export const sessionRowIsDue = ({ session }: SessionRow, today: Day): boolean =>
  session.isPlanned && session.performedOn <= today;

/** The duration that counts: typed, then that of the watch, then that of the run. */
export const sessionRowDuration = ({ session, watch }: SessionRow): CountedDuration | null =>
  sessionLoadCounted(session.durationSeconds, session.durationSource, watch?.durationSeconds ?? null);

/** Its rating times its duration; null without one of the two. */
export const sessionRowLoad = (row: SessionRow): number | null =>
  sessionLoadOf(row.session.rpe, sessionRowDuration(row)?.seconds ?? null);

/** « Force 10′ + AMRAP 12′ », the title of its card and of its page. */
export function sessionRowName({ session, parts }: SessionRow, movements: Movements, self: PartText): string {
  const lifts = session.plannedLifts.flatMap((id) => movements.get(id)?.name ?? []);
  return partTextNames(self, session.plannedSkills, lifts, parts, (part) => partTextTitle(self, part)).join(" + ");
}

export interface SessionRowScore {
  /** The title of its part, to show when there are several. */
  readonly part: string;
  /** One line, or one for each lift of a Force part. */
  readonly lines: readonly string[];
}

/** The results of a session, one for each WOD and Force part that has one; none for a plan. */
export const sessionRowScores = (
  { session, parts }: SessionRow,
  movements: Movements,
  self: PartText,
): readonly SessionRowScore[] =>
  session.isPlanned
    ? []
    : parts
        .filter(({ type }) => type === "amrap" || type === "for_time" || type === "emom" || type === "strength")
        .map((part) => ({
          part: partTextTitle(self, part),
          lines:
            part.type === "strength"
              ? partTextHeaviestLifts(self, part, movements)
              : [partTextScore(self, part, movements) ?? ""],
        }))
        .filter(({ lines }) => lines.some((line) => line !== ""));

// The list.

/** The sessions the list shows at first, and adds each time. */
export const SESSION_LIST_PAGE_SIZE = 20;

/** The number of rows of the pages that hold `rows` rows: `IndexModel.Pages`. */
export const sessionListPages = (rows: number): number =>
  (Math.trunc((rows - 1) / SESSION_LIST_PAGE_SIZE) + 1) * SESSION_LIST_PAGE_SIZE;

/**
 * How many sessions the list shows when it opens: the plans of later days come first, so it reaches past them. `days`
 * are those of every session, the latest first.
 */
export const sessionListOpened = (days: readonly Day[], today: Day): number =>
  sessionListPages(days.filter((day) => day > today).length + 1);

/** The day that heads its sessions in the list. The text of today is the screen's, around this one. */
export const sessionListDay = (day: Day, today: Day): string =>
  day === today
    ? frenchDay(day, "ddd d MMM")
    : sessionDateHeading(day, day.slice(0, 4) === today.slice(0, 4) ? "dddd d MMM" : "dddd d MMM yyyy");
