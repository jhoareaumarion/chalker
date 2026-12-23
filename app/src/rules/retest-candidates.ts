import { type Day, dayNumber } from "./days";
import { type Movement, movementIsSeeded } from "./movement";
import { type MovementCatalogue, movementCatalogueFind } from "./movement-catalogue";
import { type PrRetestsCandidate, type PrRetestsTraining, prRetestsOf } from "./pr-retests";
import type { RepMaxRecord } from "./rep-max-record";
import { roundToEven } from "./round";
import type { Session } from "./session";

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
  const seeds = new Map(
    movements
      .filter((m) => m.isLift && movementIsSeeded(m))
      .map((m) => [m.id, movementCatalogueFind(catalogue, m.nameKey)]),
  );
  const offered = records.filter((r) => {
    const seed = seeds.get(r.movementId);
    return seed?.isLift && (!seed.drop || r.reps === 1);
  });
  const trained = sessions
    .filter((s) => !s.isPlanned && s.performedOn <= today)
    .flatMap((s): PrRetestsTraining[] => {
      const work = s.parts.flatMap((p) => (p.type === "strength" ? p.sets.filter((x) => !x.isWarmup) : []));
      const training = (renfo: boolean) => (liftId: string) => ({ sessionId: s.id, on: s.performedOn, liftId, renfo });
      return [...work.map((x) => x.movementId).map(training(false)), ...s.plannedLifts.map(training(true))];
    });
  return prRetestsOf(offered, trained, today);
}

/** The age of the PR in months, as it is said. */
export const retestCandidatesMonths = (candidate: PrRetestsCandidate, today: Day): number =>
  roundToEven((dayNumber(today) - dayNumber(candidate.pr.performedOn)) / 30.44);
