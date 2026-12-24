import { expect, it } from "vitest";
import {
  automaticPrsApply,
  automaticPrsCreate,
  automaticPrsDecline,
  automaticPrsMarked,
  automaticPrsOffers,
  automaticPrsOffersOf,
} from "../../src/rules/automatic-prs";
import { prOffersAddAll } from "../../src/rules/pr-offers";
import type { RepMaxRecord } from "../../src/rules/rep-max-record";
import type { Session } from "../../src/rules/session";
import { compare } from "../comparison/compare";
import { session as made, newId, record, set, strength } from "../comparison/made-up";

interface Input {
  sessions: Session[];
  records: RepMaxRecord[];
  now: string;
  lifts: string[];
}

compare("automatic-prs", ({ sessions, records, now, lifts: ids }: Input) => {
  const lifts = new Set(ids);
  const offers = (of: readonly Session[], counted: ReadonlySet<string> | null) =>
    automaticPrsOffers(of, records, counted).map(({ session, part, set, prAtDate }) => ({
      sessionId: session.id,
      partId: part.id,
      set,
      prAtDate,
    }));
  const told = (counted: ReadonlySet<string> | null) => ({
    offers: offers(sessions, counted),
    sessions: sessions.map((session) => ({
      outcome: automaticPrsApply(session, records, now, counted, newId),
      fromOffers: automaticPrsOffersOf(session, records, counted).map(({ set }) =>
        automaticPrsCreate(session, set, now, false, newId),
      ),
    })),
    marked: sessions.map((session) => [...automaticPrsMarked(session, records, counted)]),
  });

  const [offer] = automaticPrsOffers(sessions, records, lifts);
  const session = offer && automaticPrsDecline(offer.session, offer.set.id);
  const after = sessions.map((s) => (s.id === session?.id ? session : s));
  return {
    withLifts: told(lifts),
    without: told(null),
    addedAll: prOffersAddAll(sessions, records, now, lifts, newId),
    declined: session ? { session, offers: offers(after, lifts) } : null,
  };
});

// A PR that a session recorded, then corrected by hand to a load that no set of it has.
it("marks no set of a session for a PR that none of its sets has", () => {
  const done = made("2026-12-10", [strength([set("Back squat", 1, 100)])]);
  const pr = (load: number) => [record("Back squat", 1, load, "2026-12-10", { sessionId: done.id })];
  expect(automaticPrsMarked(done, pr(105), null)).toEqual(new Set());
  expect(automaticPrsMarked(done, pr(100), null).size).toBe(1);
});
