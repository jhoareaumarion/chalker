import { type AutomaticPrsOffer, automaticPrsCreate, automaticPrsOffersOf } from "./automatic-prs";
import type { RepMaxRecord } from "./rep-max-record";
import type { Session } from "./session";
import { compareText } from "./strings";

// The page « PR trouvés » of the site (Prs/Offers.cshtml.cs): the offers of `automaticPrsOffers`, shown and all added.

/** The newest session first, then the order of its sets. */
export const prOffersInOrder = (offers: readonly AutomaticPrsOffer[]): readonly AutomaticPrsOffer[] =>
  offers.toSorted((a, b) => bySession(b.session, a.session) || a.set.order - b.set.order);

/** The records of every offer, the oldest session first: a record added is the PR the next sessions are compared with. */
export function prOffersAddAll(
  sessions: readonly Session[],
  records: readonly RepMaxRecord[],
  now: string,
  lifts: ReadonlySet<string>,
  newId: () => string,
): readonly RepMaxRecord[] {
  const added: RepMaxRecord[] = [];
  for (const session of sessions.toSorted(bySession)) {
    for (const { set } of automaticPrsOffersOf(session, [...records, ...added], lifts)) {
      const record = automaticPrsCreate(session, set, now, false, newId);
      if (record) added.push(record);
    }
  }
  return added;
}

const bySession = (a: Session, b: Session) =>
  compareText(a.performedOn, b.performedOn) || compareText(a.performedAt, b.performedAt);
