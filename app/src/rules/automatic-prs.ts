import type { Decimal } from "./decimal";
import { prRulesCurrentPr } from "./pr-rules";
import { REP_MAX_RECORD_REP_CHOICES, type RepMaxRecord } from "./rep-max-record";
import { repMaxInputValidate, repMaxRecordCreate } from "./rep-max-record-rules";
import type { Session, SessionPart } from "./session";
import { compareText } from "./strings";

// AutomaticPrs.cs: a Force set, or a Renfo set of a lift, heavier than the athlete's PR becomes a record by itself (ADR
// 0045, ADR 0060). A line of an AMRAP, a For Time or an EMOM never does: it may have been split.
//
// `lifts` holds the ids of the lifts, to count the sets of a Renfo; with null only Force sets count.

/** What saving a done session does to its records. */
export interface AutomaticPrsOutcome {
  readonly removed: readonly RepMaxRecord[];
  readonly added: readonly RepMaxRecord[];
}

/** A set that can become a record. */
export interface AutomaticPrsCountedSet {
  /** The id of the `StrengthSet` or of the `PartMovement`. */
  readonly id: string;
  readonly movementId: string;
  readonly reps: number;
  readonly loadKg: Decimal;
  /** Puts the sets of a session in the order of its parts. */
  readonly order: number;
  readonly prDeclined: boolean;
}

/** A set of an older session that would have been recorded. */
export interface AutomaticPrsOffer {
  readonly session: Session;
  readonly part: SessionPart;
  readonly set: AutomaticPrsCountedSet;
  /** The PR it beats; null for a first record. */
  readonly prAtDate: Decimal | null;
}

export interface PartSet {
  readonly part: SessionPart;
  readonly set: AutomaticPrsCountedSet;
}

/**
 * The records that saving a done session removes, those linked to it that none of its sets reaches any more, and adds: for
 * each lift and rep count of 1, 3 or 5, its heaviest set when strictly heavier than the PR on its date. `records` holds
 * the athlete's records of the lifts concerned and those linked to the session.
 */
export function automaticPrsApply(
  session: Session,
  records: readonly RepMaxRecord[],
  now: string,
  lifts: ReadonlySet<string> | null,
  newId: () => string,
): AutomaticPrsOutcome {
  if (session.isPlanned) return { removed: [], added: [] };

  const sets = automaticPrsSets(session, lifts);
  const reached = (r: RepMaxRecord) =>
    sets.some(({ set }) => set.movementId === r.movementId && set.reps === r.reps && !set.loadKg.lessThan(r.loadKg));
  const removed = records.filter((r) => r.sessionId === session.id && !reached(r));
  const kept = records.filter((r) => !removed.includes(r));
  const added = heaviest(sets).flatMap(({ set }) => {
    const pr = prToBeat(session, set, kept);
    const record = !pr || set.loadKg.greaterThan(pr.loadKg) ? automaticPrsCreate(session, set, now, true, newId) : null;
    return record ? [record] : [];
  });
  return { removed, added };
}

/** The sets of done sessions that would have been recorded, the oldest session first, but those declined. */
export const automaticPrsOffers = (
  sessions: readonly Session[],
  records: readonly RepMaxRecord[],
  lifts: ReadonlySet<string> | null,
): readonly AutomaticPrsOffer[] =>
  sessions
    .toSorted((a, b) => compareText(a.performedOn, b.performedOn) || compareText(a.performedAt, b.performedAt))
    .flatMap((session) => automaticPrsOffersOf(session, records, lifts));

/** The offers of one session. */
export function automaticPrsOffersOf(
  session: Session,
  records: readonly RepMaxRecord[],
  lifts: ReadonlySet<string> | null,
): readonly AutomaticPrsOffer[] {
  if (session.isPlanned) return [];
  return heaviest(automaticPrsSets(session, lifts))
    .filter(({ set }) => !set.prDeclined)
    .flatMap(({ part, set }) => {
      const pr = prToBeat(session, set, records);
      return !pr || set.loadKg.greaterThan(pr.loadKg) ? [{ session, part, set, prAtDate: pr?.loadKg ?? null }] : [];
    });
}

/**
 * The record a set becomes, linked to its session; null when its load is not a valid record. Only a record saved with the
 * session is celebrated, not one added from an offer.
 */
export function automaticPrsCreate(
  session: Session,
  set: AutomaticPrsCountedSet,
  now: string,
  celebrate: boolean,
  newId: () => string,
): RepMaxRecord | null {
  const day = session.performedOn;
  const { value } = repMaxInputValidate(set.reps, set.loadKg.toString(), day, null, day);
  return value && repMaxRecordCreate(set.movementId, value, now, session.id, celebrate, newId);
}

/** The session with a set declined, `CountedSet.Decline` of the C#: it is not offered any more. */
export const automaticPrsDecline = (session: Session, setId: string): Session => ({
  ...session,
  parts: session.parts.map((part) => {
    const movements = part.movements.map((m) => (m.id === setId ? { ...m, prDeclined: true } : m));
    return part.type === "strength"
      ? { ...part, movements, sets: part.sets.map((s) => (s.id === setId ? { ...s, prDeclined: true } : s)) }
      : { ...part, movements };
  }),
});

/**
 * The ids of the sets of the session to mark as a PR: for each record linked to it that is the current PR of its lift and
 * rep count among `records`, the first set of that lift, reps and load.
 */
export function automaticPrsMarked(
  session: Session,
  records: readonly RepMaxRecord[],
  lifts: ReadonlySet<string> | null,
): ReadonlySet<string> {
  const sets = automaticPrsSets(session, lifts).toSorted((a, b) => a.set.order - b.set.order);
  const marked = new Set<string>();
  for (const linked of records.filter((r) => r.sessionId === session.id)) {
    const same = (x: { readonly movementId: string; readonly reps: number }) =>
      x.movementId === linked.movementId && x.reps === linked.reps;
    if (prRulesCurrentPr(records.filter(same))?.id !== linked.id) continue;
    const found = sets.find(({ set }) => same(set) && set.loadKg.equals(linked.loadKg));
    if (found) marked.add(found.set.id);
  }
  return marked;
}

/**
 * The sets that can become a record, in the order of the session: the Force sets that are neither warm-ups nor failed and,
 * with `lifts`, the sets of a lift in a Renfo with reps and a load that is not a pair of bells, not a warm-up. With
 * `withWods` also those of an AMRAP, a For Time and an EMOM, which only feed the PRs to attempt.
 */
export function automaticPrsSets(
  session: Session,
  lifts: ReadonlySet<string> | null,
  withWods = false,
): readonly PartSet[] {
  return session.parts.flatMap((part): PartSet[] => {
    if (part.type === "strength") {
      return part.sets
        .filter((s) => !s.isWarmup && !s.failed)
        .flatMap(({ id, movementId, reps, loadKg, position, prDeclined }) =>
          // One whose load is not noted says nothing of what was lifted.
          loadKg
            ? [{ part, set: { id, movementId, reps, loadKg, order: part.position * 1000 + position, prDeclined } }]
            : [],
        );
    }
    if (!lifts || !(part.type === "accessory" || (withWods && isWod(part)))) return [];
    return part.movements.flatMap((line) => {
      const { id, movementId, reps, prDeclined } = line;
      const load = line.quantities.find((q) => q.unit === "kg" && !q.pair);
      if (line.isWarmup || reps === null || !lifts.has(movementId) || !load) return [];
      const order = part.position * 1000 + line.position * 20 + line.setPosition;
      return [{ part, set: { id, movementId, reps, loadKg: load.value, order, prDeclined } }];
    });
  });
}

const isWod = (part: SessionPart) => part.type === "amrap" || part.type === "for_time" || part.type === "emom";

const prToBeat = (session: Session, set: AutomaticPrsCountedSet, records: readonly RepMaxRecord[]) =>
  prRulesCurrentPr(
    records.filter(
      (r) => r.movementId === set.movementId && r.reps === set.reps && r.performedOn <= session.performedOn,
    ),
  );

/** The heaviest set of each lift and rep count of a record, the first in the session of equal ones. */
function heaviest(sets: readonly PartSet[]): readonly PartSet[] {
  const best = new Map<string, PartSet>();
  for (const counted of sets) {
    const { movementId, reps, loadKg, order } = counted.set;
    if (!REP_MAX_RECORD_REP_CHOICES.some((n) => n === reps) || !loadKg.greaterThan(0)) continue;
    const key = `${movementId}:${reps}`;
    const held = best.get(key)?.set;
    if (!held || (loadKg.compare(held.loadKg) || held.order - order) > 0) best.set(key, counted);
  }
  return [...best.values()];
}
