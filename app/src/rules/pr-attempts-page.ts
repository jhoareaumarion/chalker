import type { Day } from "./days";
import type { Decimal } from "./decimal";
import type { MovementCatalogue } from "./movement-catalogue";
import { type PrAttemptsData, prAttemptsReaderLoad, prAttemptsReaderPlanHolding } from "./pr-attempts-reader";
import type { PrRetestsTraining } from "./pr-retests";
import { liftPrsToAttemptBest, type PrSourceSet, type PrToAttempt } from "./prs-to-attempt";
import { retestCandidatesMonths, retestCandidatesOf } from "./retest-candidates";
import type { Session } from "./session";
import { compareText } from "./strings";

// Prs/Attempts.cshtml.cs and PrTryLines.cs: the page « PR à tenter ».

/** A lift with PRs to attempt. */
export interface PrAttemptsCard {
  readonly liftId: string;
  readonly name: string;
  readonly attempts: readonly PrToAttempt[];
  /** The rep count most worth a session. */
  readonly best: PrToAttempt;
  /** The set the card says it comes from: the newest of its rep counts. */
  readonly source: PrSourceSet;
  /** The plan of today or later that holds one of them. */
  readonly planned: Session | null;
}

/** A lift and a rep count to test again. */
export interface PrRetestCard {
  readonly liftId: string;
  readonly name: string;
  readonly reps: number;
  readonly loadKg: Decimal;
  readonly months: number;
}

export interface PrAttemptsPage {
  readonly cards: readonly PrAttemptsCard[];
  readonly retests: readonly PrRetestCard[];
}

export interface PrAttemptsPageData extends PrAttemptsData {
  /** What every done session up to today trained; `sessions` holds those of the last weeks and the plans. */
  readonly trainings: readonly PrRetestsTraining[];
}

/** With nothing in either list, the site sends back to the home page. */
export function prAttemptsPageOf(data: PrAttemptsPageData, catalogue: MovementCatalogue, today: Day): PrAttemptsPage {
  const nameOf = (liftId: string) => data.movements.find((m) => m.id === liftId)?.name ?? "";
  const cards = prAttemptsReaderLoad(data, catalogue, today).map((lift) => {
    const [newest] = lift.attempts.toSorted((a, b) => compareText(b.source.on, a.source.on));
    const best = liftPrsToAttemptBest(lift);
    return {
      liftId: lift.liftId,
      name: nameOf(lift.liftId),
      attempts: lift.attempts,
      best,
      source: (newest ?? best).source,
      planned: prAttemptsReaderPlanHolding(data.sessions, today, lift.liftId, lift.attempts),
    };
  });
  const retests = retestCandidatesOf(data.trainings, data.records, data.movements, catalogue, today).map(
    (candidate) => ({
      liftId: candidate.liftId,
      name: nameOf(candidate.liftId),
      reps: candidate.reps,
      loadKg: candidate.pr.loadKg,
      months: retestCandidatesMonths(candidate, today),
    }),
  );
  return { cards, retests };
}
