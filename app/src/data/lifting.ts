import type { Day } from "../rules/days";
import { Decimal } from "../rules/decimal";
import type { PrRetestsTraining } from "../rules/pr-retests";
import { retestCandidatesTrainings } from "../rules/retest-candidates";
import type { Session, SessionPart, StrengthSet } from "../rules/session";
import { compareText } from "../rules/strings";
import type { Database } from "../storage/database";
import type { Kind } from "../storage/tables";
import { shared } from "./shared";

// What the athlete lifted, over all the years: the offers of records and the lifts to retest look at every session, and
// whole sessions would take a second to read on a phone.

/**
 * The done sessions that hold lifting, newest first, **with their lifting and nothing else**: the sets of the Force parts
 * but the warm-ups, the lines of the Renfo parts that load a lift with a bar or one bell, and the lifts a Renfo was
 * planned for. Of a session, its day, its time and these; of a part, its type, its position and these. Give them to
 * `automaticPrsOffersOf` or `retestCandidatesLoad`, and to no rule that reads anything else: the other fields are not
 * there. To write a session, read it whole first.
 */
export const theLiftingSessions: (data: Database) => Promise<readonly Session[]> = shared((data) => data.all(lifting));

/** The trainings of every lift, of every day, for `retestCandidatesOf`: leave out those after today. */
export const theLiftTrainings: (data: Database) => Promise<readonly PrRetestsTraining[]> = shared(async (data) =>
  retestCandidatesTrainings(await theLiftingSessions(data), LAST_DAY),
);

const LAST_DAY: Day = "9999-12-31";

/** What the columns of a session give, in the three queries. */
const OF_SESSION = "s.id, s.performed_on, s.performed_at, s.created_at";

type OfSession = [string, string, string, string];
type SetRow = [...OfSession, string, number, string, number, string, number, string | null, number, number];
type LineRow = [...OfSession, string, number, string, number, number, string, number, number, string];
type PlannedRow = [...OfSession, string];

interface Held {
  readonly session: Session & { parts: SessionPart[] };
  readonly createdAt: string;
}

/** A kind that is only read. Each query answers one row, a list in JSON: much faster through the bridge. */
const lifting: Pick<Kind<Session>, "read"> = {
  async read(query, where, values) {
    const done = `with done as (select * from sessions where is_planned = 0 and ${where})`;
    const list = async <Row>(select: string, from: string): Promise<readonly Row[]> => {
      const [row] = await query(`${done} select json_group_array(json_array(${select})) as list from ${from}`, values);
      return JSON.parse(String(row?.["list"] ?? "[]")) as Row[];
    };
    const sets = await list<SetRow>(
      `${OF_SESSION}, p.id, p.position, x.id, x.position, x.movement_id, x.reps, x.load_kg, x.pr_declined, x.failed`,
      `done s join session_parts p on p.session_id = s.id and p.type = 'strength'
         join strength_sets x on x.part_id = p.id and x.is_warmup = 0`,
    );
    const lines = await list<LineRow>(
      `${OF_SESSION}, p.id, p.position, m.id, m.position, m.set_position, m.movement_id, m.reps, m.pr_declined, q.value`,
      `done s join session_parts p on p.session_id = s.id and p.type = 'accessory'
         join part_movements m on m.part_id = p.id and m.is_warmup = 0 and m.reps is not null
         join movements v on v.id = m.movement_id and v.is_lift = 1
         join part_movement_quantities q on q.part_movement_id = m.id and q.unit = 'kg' and q.pair = 0`,
    );
    const planned = await list<PlannedRow>(`${OF_SESSION}, s.planned_lifts`, "done s where s.planned_lifts <> '[]'");

    const sessions = new Map<string, Held>();
    const parts = new Map<string, SessionPart>();
    const sessionOf = ([id, performedOn, performedAt, createdAt]: OfSession): Held => {
      let held = sessions.get(id);
      if (!held) {
        const session = { id, performedOn, performedAt, createdAt, isPlanned: false, plannedLifts: [], parts: [] };
        held = { session: session as unknown as Held["session"], createdAt };
        sessions.set(id, held);
      }
      return held;
    };
    const partOf = (of: OfSession, id: string, type: "strength" | "accessory", position: number): SessionPart => {
      let part = parts.get(id);
      if (!part) {
        part = {
          id,
          type,
          position,
          movements: [],
          ...(type === "strength" && { sets: [] }),
        } as unknown as SessionPart;
        parts.set(id, part);
        sessionOf(of).session.parts.push(part);
      }
      return part;
    };

    for (const [s, on, at, created, partId, partAt, id, position, movementId, reps, load, declined, failed] of sets) {
      const part = partOf([s, on, at, created], partId, "strength", partAt);
      const set = { id, position, movementId, reps, loadKg: load === null ? null : Decimal.of(load), isWarmup: false };
      (part as unknown as { sets: unknown[] }).sets.push({ ...set, prDeclined: declined === 1, failed: failed === 1 });
    }
    for (const [
      s,
      on,
      at,
      created,
      partId,
      partAt,
      id,
      position,
      setPosition,
      movementId,
      reps,
      declined,
      kg,
    ] of lines) {
      const part = partOf([s, on, at, created], partId, "accessory", partAt);
      const line = { id, position, setPosition, movementId, reps, isWarmup: false, prDeclined: declined === 1 };
      const quantities = [{ unit: "kg", value: Decimal.of(kg), pair: false }];
      (part.movements as unknown as unknown[]).push({ ...line, quantities });
    }
    for (const [s, on, at, created, lifts] of planned) {
      const { session } = sessionOf([s, on, at, created]);
      Object.assign(session, { plannedLifts: JSON.parse(lifts) });
    }

    for (const part of parts.values()) {
      if (part.type === "strength") (part.sets as StrengthSet[]).sort((a, b) => a.position - b.position);
      (part.movements as SessionPart["movements"][number][]).sort(
        (a, b) => a.position - b.position || a.setPosition - b.setPosition,
      );
    }
    return [...sessions.values()]
      .sort(
        (a, b) =>
          compareText(b.session.performedOn, a.session.performedOn) ||
          compareText(b.session.performedAt, a.session.performedAt) ||
          compareText(b.createdAt, a.createdAt),
      )
      .map(({ session }) => {
        session.parts.sort((a, b) => a.position - b.position);
        return session;
      });
  },
};
