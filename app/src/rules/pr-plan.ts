import type { Day } from "./days";
import type { Decimal } from "./decimal";
import { frenchNumber } from "./french";
import { type Interference, liftInterferenceBetween } from "./lift-interference";
import { type LiftStartMax, liftStartMaxIsRecord } from "./lift-start";
import { type Movement, movementIsSeeded } from "./movement";
import { type MovementCatalogue, movementCatalogueFind, type SeedMovement } from "./movement-catalogue";
import { type PlanSetup, planDefaultFor, planWarmupPart } from "./plan-proposal";
import type { PrAttempt, PrSetKind } from "./pr-attempts";
import { prAttemptPlanSets, prAttemptsFor, prAttemptsWith } from "./pr-attempts-rules";
import { type Beat, beatOf } from "./pr-beat";
import { prSessionAccepts, prSessionCapMinutes } from "./pr-session";
import type { RepMaxRecord } from "./rep-max-record";
import type { LiftSets } from "./session";
import { newPartForm, newSetForm, type PartForm, partFormOneQuantityPerLine } from "./session-form";
import { type EffortOf, type SetEffortView, setEffortViewOf } from "./set-effort-view";

// Pages/Sessions/PrPlan.cshtml.cs: the plan of a PR session, one Force part for each chosen lift (ADR 0045).

export interface PrPlanData {
  readonly catalogue: MovementCatalogue;
  readonly movements: readonly Movement[];
  readonly records: readonly RepMaxRecord[];
  readonly today: Day;
}

/** A chosen lift: what to beat at the rep count, its sets and its cap. */
export interface PrPick {
  readonly lift: Movement;
  readonly seed: SeedMovement;
  readonly reps: number;
  readonly beat: Beat;
  readonly attempt: PrAttempt;
  readonly capMinutes: number;
}

export interface PrPlan {
  /** In the order in which they were chosen. */
  readonly picks: readonly PrPick[];
  /** The chosen lifts that interfere. */
  readonly pairs: readonly { readonly first: PrPick; readonly second: PrPick; readonly interference: Interference }[];
}

/** The plan of the lifts asked for; null unless they are 1 to 3 different lifts, each at a rep count it allows. */
export function prPlanOf(
  { catalogue, movements, records, today }: PrPlanData,
  asked: readonly { readonly movementId: string; readonly reps: number }[],
  newId: () => string,
): PrPlan | null {
  const lifts = movements.filter((m) => m.isLift);
  const chosen = asked.flatMap(({ movementId, reps }) => {
    const movement = lifts.find((m) => m.id === movementId && movementIsSeeded(m));
    const seed = movement && movementCatalogueFind(catalogue, movement.nameKey);
    return movement && seed?.isLift ? [{ movement, seed, reps }] : [];
  });
  if (chosen.length !== asked.length || !prSessionAccepts(chosen)) return null;

  const picks = chosen.map(
    ({ movement: lift, seed, reps }): PrPick => ({
      lift,
      seed,
      reps,
      beat: beatOf(lift, reps, lifts, records, catalogue, today),
      attempt: prAttemptsFor(lift, seed, reps, lifts, records, catalogue, today, newId),
      capMinutes: prSessionCapMinutes(seed, reps),
    }),
  );
  const pairs = picks.flatMap((first, i) =>
    picks.slice(i + 1).flatMap((second) => {
      const interference = liftInterferenceBetween(first.seed, second.seed);
      return interference ? [{ first, second, interference }] : [];
    }),
  );
  return { picks, pairs };
}

/** The parts the form opens on. The examples of a first-PR search are not sets, and the run chooses those after the first. */
export const prPlanParts = (picks: readonly PrPick[], warmupEnabled: boolean): readonly PartForm[] =>
  picks.map(({ lift, attempt, capMinutes }) =>
    newPartForm({
      type: "strength",
      firstPrSearch: attempt.basis === "firstPr" && !attempt.drop,
      lifts: [lift.id],
      forceCapMin: String(capMinutes),
      sets: prAttemptPlanSets(attempt).map((set) =>
        newSetForm({
          reps: String(set.reps),
          load: frenchNumber(set.loadKg, "0.##"),
          warmup: warmupEnabled && set.kind === "warmup",
        }),
      ),
    }),
  );

/** The PR session as it is proposed: a warm-up for the muscles of its lifts (ADR 0077, in the app only), then its parts. */
export function prPlanProposal(setup: PlanSetup, picks: readonly PrPick[]): readonly PartForm[] {
  const muscles = [...new Set(picks.flatMap(({ seed }) => seed.muscles.principal))];
  const warmup = planWarmupPart(setup, muscles, null);
  return [partFormOneQuantityPerLine(warmup, setup.choices, planDefaultFor(setup)), ...prPlanParts(picks, true)];
}

/** A chosen lift once the athlete changed the sets of its part; null for a part that is not the one of a chosen lift. */
export function prPlanLiftChanged(picks: readonly PrPick[], part: LiftSets, warmupEnabled: boolean): PrPick | null {
  const [id] = part.sets.map((s) => s.movementId);
  const pick = picks.find((p) => p.lift.id === id);
  if (!pick || part.sets.some((s) => s.movementId !== id)) return null;
  const sets = part.sets
    .toSorted((a, b) => a.position - b.position)
    .map(({ reps, loadKg, isWarmup }) => ({ reps, loadKg, warmup: isWarmup }));
  return { ...pick, attempt: prAttemptsWith(pick.attempt, pick.seed, sets, warmupEnabled) };
}

/** A set of a lift, or the rest before the next one. */
export type SetTile =
  | {
      readonly kind: PrSetKind;
      readonly reps: number;
      readonly loadKg: Decimal;
      /** Its share of the 1RM; null without one. */
      readonly effort: SetEffortView | null;
    }
  | { readonly kind: "rest"; readonly restSeconds: number };

/** The sets of the plan and the rests between them, each set with its share of `maxKg`. */
export function prPlanTiles(attempt: PrAttempt, maxKg: Decimal | null, basis: EffortOf): readonly SetTile[] {
  const sets = prAttemptPlanSets(attempt);
  return sets.flatMap(({ reps, loadKg, kind, restSeconds }, i): readonly SetTile[] => {
    const effort = maxKg && setEffortViewOf(reps, loadKg, maxKg, basis);
    const tile = { kind, reps, loadKg, effort };
    return i < sets.length - 1 ? [tile, { kind: "rest", restSeconds }] : [tile];
  });
}

/** The tiles of a lift of a PR session: told against its 1RM. */
export const prPlanTilesOf = ({ attempt }: Pick<PrPick, "attempt">): readonly SetTile[] =>
  prPlanTiles(attempt, attempt.max?.loadKg ?? null, "max");

/** The tiles of a lift of a Renfo for its PR: told against the 1RM it starts from. */
export const prPlanTilesOfRenfo = (attempt: PrAttempt, max: LiftStartMax): readonly SetTile[] =>
  prPlanTiles(attempt, max.loadKg, max.kind === "base" ? "start" : liftStartMaxIsRecord(max) ? "max" : "estimate");
