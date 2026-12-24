import { type Day, dayNumber } from "./days";
import { type Movement, movementIsSeeded } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import { PR_RETESTS_MIN_AGE_DAYS, type PrRetestsCandidate, type PrRetestsTraining, prRetestsOf } from "./pr-retests";
import { prRulesCurrentPr } from "./pr-rules";
import type { RepMaxRecord } from "./rep-max-record";
import { roundToEven } from "./round";
import type { Session } from "./session";
import { compareText } from "./strings";

// RetestCandidates.cs of the site: the lifts worth retesting, for the home page and the picker of a PR session (ADR 0048).

/**
 * The candidates among the lifts the picker shows, a lift that is dropped at 1 rep only. The trainings are the done
 * sessions up to today: a Force set that is not a warm-up, or a Renfo planned for the lift.
 */
export function retestCandidatesLoad(
  sessions: readonly Session[],
  records: readonly RepMaxRecord[],
  movements: readonly Movement[],
  catalogue: MovementCatalogue,
  today: Day,
): readonly PrRetestsCandidate[] {
  const offered = offeredRecords(records, movements, catalogue);
  const trained = sessions
    .filter((s) => !s.isPlanned && s.performedOn <= today)
    .flatMap((s): PrRetestsTraining[] => {
      const work = s.parts.flatMap((p) => (p.type === "strength" ? p.sets.filter((x) => !x.isWarmup) : []));
      const training = (renfo: boolean) => (liftId: string) => ({ sessionId: s.id, on: s.performedOn, liftId, renfo });
      return [...work.map((x) => x.movementId).map(training(false)), ...s.plannedLifts.map(training(true))];
    });
  return prRetestsOf(offered, trained, today);
}

/**
 * The oldest of the current PRs that are old enough to retest: only the sessions since can tell that the lift was trained.
 * Null when none is old enough, and no session has to be read.
 */
export function retestCandidatesSince(
  records: readonly RepMaxRecord[],
  movements: readonly Movement[],
  catalogue: MovementCatalogue,
  today: Day,
): Day | null {
  const offered = offeredRecords(records, movements, catalogue);
  const [first] = offered
    .flatMap((record) => {
      const pr = prRulesCurrentPr(offered.filter((r) => r.movementId === record.movementId && r.reps === record.reps));
      const old = pr && dayNumber(today) - dayNumber(pr.performedOn) >= PR_RETESTS_MIN_AGE_DAYS;
      return old ? [pr.performedOn] : [];
    })
    .sort(compareText);
  return first ?? null;
}

/** The age of the PR in months, as it is said. */
export const retestCandidatesMonths = (candidate: PrRetestsCandidate, today: Day): number =>
  roundToEven((dayNumber(today) - dayNumber(candidate.pr.performedOn)) / 30.44);

/** The records of the lifts and rep counts that the picker shows. */
function offeredRecords(
  records: readonly RepMaxRecord[],
  movements: readonly Movement[],
  catalogue: MovementCatalogue,
) {
  const seeds = new Map(
    movements
      .filter((m) => m.isLift && movementIsSeeded(m))
      .map((m) => [m.id, movementCatalogueFind(catalogue, m.nameKey)]),
  );
  return records.filter((r) => {
    const seed = seeds.get(r.movementId);
    return seed?.isLift && (!seed.drop || r.reps === 1);
  });
}
